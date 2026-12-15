# Operations

This guide describes how to run Tsundoku with Docker behind a reverse proxy, how to back it up and how to recover from a broken sign-in configuration. Keycloak is described in [keycloak.md](keycloak.md). The architecture and all decisions are described in the [concept](concept.md).

All host names in this guide are placeholders: replace `app.example.com` and `auth.example.com` with your own domains.

## Contents

1. [Topology](#topology)
2. [Configuration](#configuration)
3. [Containers](#containers)
4. [First start and setup token](#first-start-and-setup-token)
5. [Reverse proxy](#reverse-proxy)
6. [Health and logs](#health-and-logs)
7. [Updates](#updates)
8. [Backup and restore](#backup-and-restore)
9. [Lock-out recovery](#lock-out-recovery)

## Topology

```
Internet ─► Reverse proxy (TLS)
              ├─ app.example.com  ─► tsundoku ──────┐  network: tsundoku-backend
              │                                      └─► tsundoku-db (PostgreSQL)
              └─ auth.example.com ─► keycloak ──────┐  network: keycloak-backend
                                                     └─► keycloak-db (PostgreSQL)
```

- Tsundoku and Keycloak each use **their own PostgreSQL instance**. The identity database never shares an instance, credentials or network with the application database, so a compromise of the application does not expose identity data.
- The database containers are only attached to their internal backend network and publish no ports.
- Tsundoku and Keycloak are reachable only through the reverse proxy. Tsundoku trusts the `X-Forwarded-*` headers of any proxy, so its port must not be exposed to the internet directly.
- Tsundoku talks to Keycloak exclusively through its public URL (`https://auth.example.com`), the same URL the browser uses.

## Configuration

The container requires exactly one environment variable:

| Variable | Example |
|---|---|
| `ConnectionStrings__Database` | `Host=tsundoku-db;Database=tsundoku;Username=tsundoku;Password=<password>` |

Everything else is configured in the app and stored in the database:

- The sign-in (Keycloak authority, client ID, client secret) and the public base URL are entered in the first-run setup wizard.
- The Data Protection keys, which encrypt the cookies and the secrets stored in the database, are generated automatically and stored in the database.
- The container listens on port `8080`. The migrations of the database run automatically on startup.

Any setting can still be overridden with standard ASP.NET Core environment variables (for example `Oidc__ClientSecret`), but none of them is required.

## Containers

The following Compose file is an example for Tsundoku and its database. Keycloak and the reverse proxy are not included; see [keycloak.md](keycloak.md) for Keycloak.

```yaml
services:
  tsundoku:
    image: ghcr.io/thoenissen/tsundoku:latest
    restart: unless-stopped
    environment:
      ConnectionStrings__Database: "Host=tsundoku-db;Database=tsundoku;Username=tsundoku;Password=${TSUNDOKU_DB_PASSWORD}"
    depends_on:
      - tsundoku-db
    networks:
      - tsundoku-backend
      - proxy

  tsundoku-db:
    image: postgres:18
    restart: unless-stopped
    environment:
      POSTGRES_DB: tsundoku
      POSTGRES_USER: tsundoku
      POSTGRES_PASSWORD: ${TSUNDOKU_DB_PASSWORD}
    volumes:
      - tsundoku-db:/var/lib/postgresql
    networks:
      - tsundoku-backend

networks:
  tsundoku-backend:
    internal: true
  proxy:
    external: true

volumes:
  tsundoku-db:
```

- `proxy` is the network shared with your reverse proxy. Do not publish port `8080` on the host.
- Keep `TSUNDOKU_DB_PASSWORD` in an `.env` file next to the Compose file and protect it like any other secret.
- The image runs as a non-root user and contains no shell.

## First start and setup token

On the first start the database is empty and Tsundoku runs in **setup mode**: every page redirects to `/setup`. Tsundoku writes a one-time setup token to the log, which protects the wizard while no sign-in exists yet:

```shell
docker logs tsundoku 2>&1 | grep "setup token"
```

The log is written as JSON; the token is the 32-character hexadecimal value in the message, and it is also available as the `SetupToken` property of the entry.

1. Prepare the Keycloak realm and client as described in [keycloak.md](keycloak.md).
2. Open `https://app.example.com`. You are redirected to the setup wizard.
3. Enter the setup token.
4. Check the public base URL (prefilled from the request) and enter the authority (for example `https://auth.example.com/realms/tsundoku`), the client ID and the client secret.
5. Save. Tsundoku fetches the OpenID Connect discovery document of the authority, stores the settings and redirects you to the Keycloak sign-in. No restart is required.

Every restart in setup mode generates a new token. Once the setup is complete, the setup API answers `404` and the wizard is no longer available.

## Reverse proxy

TLS is terminated by the reverse proxy. Whatever proxy you use, it must:

- Forward `app.example.com` to the container on port `8080` over HTTP.
- Send `X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Host`. Tsundoku builds the OpenID Connect redirect URIs from them, so without them Keycloak rejects the sign-in with an invalid redirect URI.
- Allow request bodies of a few megabytes (cover images are uploaded later).
- **Not cache** `/service-worker.js`, `/service-worker-assets.js` and `/manifest.webmanifest`. If these files are cached, installed apps never see a new version. Tsundoku sends `Cache-Control: no-cache` for them; make sure the proxy or CDN respects it or add an explicit bypass rule.
- Keep `/health` reachable for your monitoring, or restrict it to your network.

Tsundoku sends its own security headers (Content Security Policy, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy`). Do not override them in the proxy. HSTS is the responsibility of the proxy.

Notes for common proxies:

- **Nginx Proxy Manager:** create a proxy host for `app.example.com` with scheme `http`, host `tsundoku` and port `8080`, request a certificate and enable "Force SSL". The forwarded headers are set by default.
- **Traefik:** route `Host(\`app.example.com\`)` to the service on port `8080` with a TLS certificate resolver. Traefik sets the forwarded headers by default.
- **Caddy:** `app.example.com { reverse_proxy tsundoku:8080 }`. Caddy sets the forwarded headers by default.
- **Cloudflare Tunnel:** point a public hostname to `http://tsundoku:8080`. Add a cache rule that bypasses the cache for the service worker files and the manifest listed above.

## Health and logs

- `GET /health` answers `200 Healthy` while the application runs and the database is reachable, otherwise `503 Unhealthy`. It requires no authentication.
- Logs are written to stdout as structured JSON, one entry per line. They contain no secrets; the only exception is the setup token in setup mode.

## Updates

The image `ghcr.io/thoenissen/tsundoku:latest` follows the `main` branch; releases are also tagged with their version (for example `1.0.0`). To update:

```shell
docker compose pull tsundoku
docker compose up -d tsundoku
```

The migrations of the database run automatically on startup. Create a backup before updating to a new major version.

## Backup and restore

A backup must contain **both** databases: the application database (collection, settings, Data Protection keys) and the Keycloak database (users and credentials). Both backups contain secrets and must be stored in a protected location. The Data Protection keys in the application database are required to decrypt the stored secrets, so always restore the whole application database.

### Backup script

The following script creates timestamped backups of both databases in the custom format of `pg_dump` and removes backups older than the retention period. Adjust the container names, users and paths to your installation.

```bash
#!/usr/bin/env bash
set -euo pipefail

BACKUP_DIR="/srv/backups/tsundoku"
RETENTION_DAYS=14
TIMESTAMP="$(date +%Y%m%d-%H%M%S)"

mkdir -p "$BACKUP_DIR"
chmod 700 "$BACKUP_DIR"

# container:user:database
DATABASES=(
  "tsundoku-db:tsundoku:tsundoku"
  "keycloak-db:keycloak:keycloak"
)

for entry in "${DATABASES[@]}"; do
  IFS=":" read -r container user database <<< "$entry"
  target="$BACKUP_DIR/$database-$TIMESTAMP.dump"

  docker exec "$container" pg_dump -U "$user" -d "$database" -Fc > "$target.tmp"
  mv "$target.tmp" "$target"
  chmod 600 "$target"
done

find "$BACKUP_DIR" -name "*.dump" -type f -mtime "+$RETENTION_DAYS" -delete
```

Run it daily, for example with a cron entry such as `30 3 * * * /usr/local/bin/tsundoku-backup.sh`, and copy the backup directory to another machine.

### Restore

1. Stop the application that uses the database, so no connections are open:

   ```shell
   docker compose stop tsundoku
   ```

2. Restore the dump into the empty or existing database. `--clean --if-exists` drops the existing objects first:

   ```shell
   docker exec -i tsundoku-db pg_restore -U tsundoku -d tsundoku --clean --if-exists --no-owner < /srv/backups/tsundoku/tsundoku-20260101-033000.dump
   ```

3. Start the application again:

   ```shell
   docker compose start tsundoku
   ```

Restore the Keycloak database the same way with `keycloak-db`, the `keycloak` user and the Keycloak container stopped.

## Lock-out recovery

If the sign-in no longer works because of a wrong Keycloak configuration (for example after Keycloak moved to another domain), delete the stored sign-in settings and restart Tsundoku. It starts in setup mode again and writes a new setup token to the log:

```shell
docker exec -i tsundoku-db psql -U tsundoku -d tsundoku -c "DELETE FROM system_settings WHERE key LIKE 'Oidc:%';"
docker compose restart tsundoku
```

The collection and all other settings are kept. Settings passed as environment variables (for example `Oidc__Authority`) take precedence over the stored settings and have to be removed from the container configuration as well.
