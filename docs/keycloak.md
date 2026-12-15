# Keycloak

Tsundoku signs users in through [Keycloak](https://www.keycloak.org/) with OpenID Connect. The server runs the sign-in (Backend-for-Frontend): it is a confidential client using the authorization code flow with PKCE, and the browser only receives an HttpOnly cookie.

All host names are placeholders: replace `app.example.com` (Tsundoku) and `auth.example.com` (Keycloak) with your own domains.

## Containers

Keycloak runs behind the same reverse proxy as Tsundoku and uses its **own** PostgreSQL instance on its own network. Never share the database instance, its credentials or its network with Tsundoku.

```yaml
services:
  keycloak:
    image: quay.io/keycloak/keycloak:26.4
    command: start
    restart: unless-stopped
    environment:
      KC_HOSTNAME: https://auth.example.com
      KC_PROXY_HEADERS: xforwarded
      KC_HTTP_ENABLED: "true"
      KC_DB: postgres
      KC_DB_URL: jdbc:postgresql://keycloak-db:5432/keycloak
      KC_DB_USERNAME: keycloak
      KC_DB_PASSWORD: ${KEYCLOAK_DB_PASSWORD}
      KC_BOOTSTRAP_ADMIN_USERNAME: admin
      KC_BOOTSTRAP_ADMIN_PASSWORD: ${KEYCLOAK_ADMIN_PASSWORD}
    depends_on:
      - keycloak-db
    networks:
      - keycloak-backend
      - proxy

  keycloak-db:
    image: postgres:18
    restart: unless-stopped
    environment:
      POSTGRES_DB: keycloak
      POSTGRES_USER: keycloak
      POSTGRES_PASSWORD: ${KEYCLOAK_DB_PASSWORD}
    volumes:
      - keycloak-db:/var/lib/postgresql
    networks:
      - keycloak-backend

networks:
  keycloak-backend:
    internal: true
  proxy:
    external: true

volumes:
  keycloak-db:
```

- `KC_HOSTNAME` must be the public URL. Keycloak uses it as issuer, and Tsundoku rejects an authority whose discovery document reports a different issuer.
- `KC_PROXY_HEADERS=xforwarded` makes Keycloak trust the forwarded headers of the reverse proxy; `KC_HTTP_ENABLED=true` allows the plain HTTP connection between proxy and container.
- The bootstrap admin is only meant for the first sign-in. Create a permanent administrator in the `master` realm and delete the bootstrap admin afterwards.
- Proxy `auth.example.com` to the container on port `8080`.

### Restrict the admin console

The admin console (`/admin`) should not be reachable from the internet. Block `https://auth.example.com/admin` at the reverse proxy or restrict it to your local network, and use the console only from there. The paths `/realms/` and `/resources/` must stay public, because the browser and Tsundoku use them for the sign-in.

## Realm

1. Sign in to the admin console and create a realm named `tsundoku`.
2. **Realm settings → Login:** turn **User registration** off. Users are created by an administrator only.
3. Optionally turn on **Forgot password** and **Remember me** and configure an email server under **Realm settings → Email**.
4. **Multi-factor authentication (recommended):** under **Authentication → Required actions**, enable **Configure OTP** and set it as default action, or make OTP mandatory in the browser flow. Every user then sets up an authenticator app on the first sign-in.

### Users

Create every user under **Users → Add user** and set a temporary password under **Credentials**. Fill in **First name** and **Last name**: Tsundoku shows the full name (`name` claim) and falls back to the username.

There are no roles: every user who can sign in has full access to the shared collection.

## Client

Create the client under **Clients → Create client**:

| Setting | Value |
|---|---|
| Client type | OpenID Connect |
| Client ID | `tsundoku-web` |
| Client authentication | On (confidential client) |
| Authentication flow | Standard flow only; turn off direct access grants, implicit flow and service accounts |
| Root URL / Home URL | `https://app.example.com` |
| Valid redirect URIs | `https://app.example.com/signin-oidc` |
| Valid post logout redirect URIs | `https://app.example.com/signout-callback-oidc` |
| Web origins | leave empty (the browser never calls Keycloak with JavaScript) |

Then open **Advanced → Advanced settings** of the client and set **Proof Key for Code Exchange Code Challenge Method** to `S256`.

Copy the client secret from the **Credentials** tab.

## Values for the setup wizard

| Field | Value |
|---|---|
| Public base URL | `https://app.example.com` |
| Authority | `https://auth.example.com/realms/tsundoku` |
| Client ID | `tsundoku-web` |
| Client secret | the secret from the **Credentials** tab |

The wizard shows the redirect URIs derived from the public base URL, so you can compare them with the client settings. If the sign-in fails after the setup, follow the [lock-out recovery](operations.md#lock-out-recovery).
