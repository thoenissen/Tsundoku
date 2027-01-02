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
- Tsundoku talks to Keycloak exclusively through its public URL (`https://auth.example.com`), the same URL the browser uses. The Tsundoku container must therefore be able to resolve and reach that name, see [Reaching Keycloak from the container](#reaching-keycloak-from-the-container).

## Configuration

The container requires exactly one environment variable:

| Variable | Example |
|---|---|
| `ConnectionStrings__Database` | `Host=tsundoku-db;Database=tsundoku;Username=tsundoku;Password=<password>` |

Everything else is configured in the app and stored in the database:

- The sign-in (Keycloak authority, client ID, client secret) and the public base URL are entered in the first-run setup wizard. The public base URL (for example `https://app.example.com`) must use HTTPS and must not contain a path; Tsundoku builds the OpenID Connect redirect URIs from it.
- The Data Protection keys, which encrypt the cookies and the secrets stored in the database, are generated automatically and stored in the database.
- The container listens on port `8080`. The migrations of the database run automatically on startup.
- The AniList API client, the Google Books API key and the time zone are entered on the system settings page (**Settings → System settings**). [anilist.md](anilist.md) describes how to register the AniList API client. Google Books only answers metadata lookups with an API key; without one, the lookups use the Deutsche Nationalbibliothek and Open Library.

Any setting can still be overridden with standard ASP.NET Core environment variables (for example `Oidc__ClientSecret`), but none of them is required. The system settings page shows an overridden setting as locked.

## Containers

The following Compose file is an example for Tsundoku and its database. Keycloak and the reverse proxy are not included; see [keycloak.md](keycloak.md) for Keycloak.

```yaml
services:
  tsundoku:
    image: ghcr.io/thoenissen/tsundoku:latest
    container_name: tsundoku
    restart: unless-stopped
    environment:
      ConnectionStrings__Database: "Host=tsundoku-db;Database=tsundoku;Username=tsundoku;Password=${TSUNDOKU_DB_PASSWORD}"
    depends_on:
      tsundoku-db:
        condition: service_healthy
    networks:
      - tsundoku-backend
      - proxy

  tsundoku-db:
    image: postgres:19
    container_name: tsundoku-db
    restart: unless-stopped
    environment:
      POSTGRES_DB: tsundoku
      POSTGRES_USER: tsundoku
      POSTGRES_PASSWORD: ${TSUNDOKU_DB_PASSWORD}
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U tsundoku -d tsundoku"]
      interval: 10s
      timeout: 5s
      retries: 5
      start_period: 30s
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
- The fixed container names (`tsundoku`, `tsundoku-db`) are used by the `docker` commands in this guide. If you change them, adjust the commands accordingly. Run the `docker compose` commands in the directory of the Compose file.
- The health check of the database lets Compose start Tsundoku only once PostgreSQL accepts connections. If the database is still not reachable, Tsundoku waits and retries for a short time on startup, and `restart: unless-stopped` restarts it if it gives up.
- The image runs as a non-root user and contains no shell.

## First start and setup token

On the first start the database is empty and Tsundoku runs in **setup mode**: every page redirects to `/setup`. Tsundoku writes a one-time setup token to the log, which protects the wizard while no sign-in exists yet:

```shell
docker logs tsundoku 2>&1 | grep "setup token" | tail -n 1
```

The log is written as JSON; the token is the 32-character hexadecimal value in the message, and it is also available as the `SetupToken` property of the entry.

Every start in setup mode (including every restart of the container) writes a new token to the log, and only the newest one is valid. The command above therefore shows only the last entry.

1. Prepare the Keycloak realm and client as described in [keycloak.md](keycloak.md).
2. Open `https://app.example.com`. You are redirected to the setup wizard.
3. Enter the setup token.
4. Check the public base URL (prefilled from the request; it must use HTTPS and must not contain a path) and enter the authority (for example `https://auth.example.com/realms/tsundoku`), the client ID and the client secret. The wizard shows the redirect URIs built from the public base URL, `<public base URL>/signin-oidc` and `<public base URL>/signout-callback-oidc`, which must match the Keycloak client.
5. Save. Tsundoku fetches the OpenID Connect discovery document of the authority, stores the settings and redirects you to the Keycloak sign-in. No restart is required.

Once the setup is complete, the setup API answers `404` and the wizard is no longer available.

## Reverse proxy

TLS is terminated by the reverse proxy. Whatever proxy you use, it must:

- Forward `app.example.com` to the container on port `8080` over HTTP.
- Serve Tsundoku at the root of its own host name (`https://app.example.com/`). A path prefix such as `https://example.com/tsundoku/` is not supported.
- Send `X-Forwarded-For` and `X-Forwarded-Proto`, and either `X-Forwarded-Host` or the original `Host` header. Tsundoku uses them to detect the client address, the HTTPS scheme (required for its secure cookies) and the host name, which prefills the public base URL in the setup wizard.
- Allow request bodies of at least 5 MB for uploaded cover images.
- Allow responses that take up to 100 seconds, because a search on AniList and the manual synchronization of the reading progress can wait for its rate limit. A shorter proxy timeout ends them with an error of the proxy.
- **Not cache** `/service-worker.js`, `/service-worker-assets.js` and `/manifest.webmanifest`. If these files are cached, installed apps never see a new version. Tsundoku sends `Cache-Control: no-cache` for them; make sure the proxy or CDN respects it or add an explicit bypass rule.
- Keep `/health` reachable for your monitoring, or restrict it to your network.

Tsundoku sends its own security headers (Content Security Policy, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy`). Do not override them in the proxy. HSTS is the responsibility of the proxy.

Notes for common proxies:

- **Nginx Proxy Manager:** create a proxy host for `app.example.com` with scheme `http`, host `tsundoku` and port `8080`, request a certificate and enable "Force SSL". It passes the original `Host` header and sets `X-Forwarded-For` and `X-Forwarded-Proto` by default.
- **Traefik:** route `Host(\`app.example.com\`)` to the service on port `8080` with a TLS certificate resolver. Traefik sets the forwarded headers by default.
- **Caddy:** `app.example.com { reverse_proxy tsundoku:8080 }`. Caddy sets the forwarded headers by default.
- **Cloudflare Tunnel:** point a public hostname to `http://tsundoku:8080`. Add a cache rule that bypasses the cache for the service worker files and the manifest listed above.

### Reaching Keycloak from the container

Tsundoku fetches the discovery document, the signing keys and the tokens from the public Keycloak URL (`https://auth.example.com`) from inside its container. That name must resolve to an address the container can reach, and the connection must present the valid certificate of `auth.example.com`. Many routers do not support NAT loopback (hairpinning), so a name that resolves to the public IP address of your network may not be reachable from inside it. In that case, let the name point to the reverse proxy inside your network, for example:

- with split DNS: your local DNS server resolves `auth.example.com` to the local address of the reverse proxy, or
- with a network alias for the reverse proxy on the shared `proxy` network:

  ```yaml
  services:
    reverse-proxy:
      networks:
        proxy:
          aliases:
            - auth.example.com
  ```

- or with an `extra_hosts` entry for the `tsundoku` service, if the reverse proxy publishes port `443` on the Docker host:

  ```yaml
  services:
    tsundoku:
      extra_hosts:
        - "auth.example.com:host-gateway"
  ```

If the name cannot be reached, the setup wizard reports that the authority cannot be reached.

## Health and logs

- `GET /health` answers `200 Healthy` while the application runs and the database is reachable, otherwise `503 Unhealthy`. It requires no authentication.
- The image defines no Docker `HEALTHCHECK`: it is a chiseled image without a shell or `curl` to run one. Monitor `https://app.example.com/health` from your reverse proxy or your monitoring instead.
- Logs are written to stdout as structured JSON, one entry per line. They contain no secrets; the only exception is the setup token in setup mode.

## Updates

The image `ghcr.io/thoenissen/tsundoku:latest` follows the `main` branch; releases are also tagged with their version (for example `1.0.0`). To update:

```shell
docker compose pull tsundoku
docker compose up -d tsundoku
```

The migrations of the database run automatically on startup. Create a backup before updating to a new major version.

### Upgrading PostgreSQL from 18 to 19

This section applies to installations that still run the database containers with `postgres:18`. PostgreSQL 19 cannot read the data files of PostgreSQL 18, so changing only the image is not enough: the new container finds the old data in the volume, logs an error and does not start. Nothing is lost in that case; set the image back to `postgres:18` and run `docker compose up -d` to continue with the old version.

The upgrade dumps the database from PostgreSQL 18 and restores it into PostgreSQL 19 on a new volume. The old volume stays untouched as a way back. The dump contains secrets, so protect it like any other [backup](#backup-and-restore).

1. Stop Tsundoku and dump the database while the old database container is still running. Continue only if `pg_dump` reports no error:

   ```shell
   docker compose stop tsundoku
   mkdir -p /srv/backups/tsundoku
   (umask 077; docker exec tsundoku-db pg_dump -U tsundoku -d tsundoku -Fc > /srv/backups/tsundoku/tsundoku-postgres18.dump)
   ```

   The [backup script](#backup-script) deletes this dump like any other once it is older than the retention period. Copy it to another directory if you want to keep it longer.

2. In the Compose file, change the image and give the database a new volume. Leave the rest of the file as it is:

   ```yaml
   services:
     tsundoku-db:
       image: postgres:19
       volumes:
         - tsundoku-db-19:/var/lib/postgresql

   volumes:
     tsundoku-db-19:
   ```

3. Start only the database, which creates an empty `tsundoku` database, and restore the dump into it. The restore runs in a single transaction, so it can simply be repeated if it fails:

   ```shell
   docker compose up -d --wait tsundoku-db
   docker exec -i tsundoku-db pg_restore -U tsundoku -d tsundoku --no-owner --single-transaction < /srv/backups/tsundoku/tsundoku-postgres18.dump
   ```

4. Start Tsundoku and check that you can sign in and that the collection is complete:

   ```shell
   docker compose up -d tsundoku
   ```

To go back, stop Tsundoku, restore the old image and volume in the Compose file and run `docker compose up -d`. Changes made after the upgrade are then lost. Once you no longer need the way back, delete the old volume with `docker volume rm`; `docker volume ls` shows its full name, which Compose prefixes with the project name.

The Keycloak database is a separate instance and is upgraded independently; it can also stay on `postgres:18`. Read the [note on the PostgreSQL version](keycloak.md#containers) first, then follow the same steps in the directory of the Keycloak Compose file and replace `tsundoku` with `keycloak` in the commands, the volume and the name of the dump. Nobody can sign in to Tsundoku while Keycloak is stopped.

## Backup and restore

A backup must contain **both** databases: the application database (collection, settings, Data Protection keys) and the Keycloak database (users and credentials). Both backups contain secrets and must be stored in a protected location. The Data Protection keys in the application database are required to decrypt the stored secrets, so always restore the whole application database.

### Backup script

The following script creates timestamped backups of both databases in the custom format of `pg_dump` and removes backups older than the retention period. It uses the container names, users and databases of the Compose files in this guide and in [keycloak.md](keycloak.md); adjust them and the paths to your installation.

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

A backup is always restored into a new, empty database. Restoring into the existing database would keep tables that were added by newer migrations after the backup was taken, and Tsundoku would fail to migrate the restored database on startup.

1. Stop the application that uses the database, so no connections are open. The database container keeps running:

   ```shell
   docker compose stop tsundoku
   ```

2. Drop the database and create it again, empty and owned by the `tsundoku` user. `dropdb` fails if a connection is still open; in that case check that the application is stopped.

   ```shell
   docker exec tsundoku-db dropdb -U tsundoku --maintenance-db=postgres tsundoku
   docker exec tsundoku-db createdb -U tsundoku --maintenance-db=postgres -O tsundoku tsundoku
   ```

3. Restore the dump into the new database:

   ```shell
   docker exec -i tsundoku-db pg_restore -U tsundoku -d tsundoku --no-owner < /srv/backups/tsundoku/tsundoku-20260101-033000.dump
   ```

4. Start the application again. It applies the migrations that are newer than the backup:

   ```shell
   docker compose start tsundoku
   ```

The devices notice the restored database at their next synchronization and load the collection again.

Restore the Keycloak database the same way, in the directory of the Keycloak Compose file:

```shell
docker compose stop keycloak
docker exec keycloak-db dropdb -U keycloak --maintenance-db=postgres keycloak
docker exec keycloak-db createdb -U keycloak --maintenance-db=postgres -O keycloak keycloak
docker exec -i keycloak-db pg_restore -U keycloak -d keycloak --no-owner < /srv/backups/tsundoku/keycloak-20260101-033000.dump
docker compose start keycloak
```

## Lock-out recovery

If the sign-in no longer works because of a wrong Keycloak configuration (for example after Keycloak moved to another domain), delete the stored sign-in settings and restart Tsundoku. It starts in setup mode again and writes a new setup token to the log:

```shell
docker exec tsundoku-db psql -U tsundoku -d tsundoku -c "DELETE FROM system_settings WHERE key LIKE 'Oidc:%';"
docker compose restart tsundoku
docker logs tsundoku 2>&1 | grep "setup token" | tail -n 1
```

The collection and all other settings are kept. Settings passed as environment variables (for example `Oidc__Authority`) take precedence over the stored settings and have to be removed from the container configuration as well.
