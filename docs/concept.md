# Tsundoku – Project Concept

> **Tsundoku** (積ん読): the Japanese word for acquiring books and letting them pile up unread.

This document is the single source of truth for the scope, architecture and implementation plan of Tsundoku. All GitHub issues reference the sections below.

## Table of Contents

1. [Vision](#1-vision)
2. [Fixed Constraints](#2-fixed-constraints)
3. [Architecture](#3-architecture)
4. [Deployment and Operations](#4-deployment-and-operations)
5. [Configuration and First-Run Setup](#5-configuration-and-first-run-setup)
6. [Data Model](#6-data-model)
7. [Domain Rules](#7-domain-rules)
8. [Integrations](#8-integrations)
9. [Offline Support](#9-offline-support)
10. [User Interface](#10-user-interface)
11. [Cross-Cutting Concerns](#11-cross-cutting-concerns)
12. [Repository, CI/CD and Development Workflow](#12-repository-cicd-and-development-workflow)
13. [Milestones](#13-milestones)
14. [Backlog](#14-backlog)
15. [Risks](#15-risks)

---

## 1. Vision

Tsundoku is a self-hosted progressive web app (PWA) for tracking a **shared manga and light novel collection**:

- Every single volume has its own ownership status.
- Orders (including pre-orders) are linked to the volumes they contain.
- Reading progress is pulled from **AniList**, separately for every user.
- Volumes are marked as received by **scanning the barcode** with a phone camera.
- The app keeps working **offline**, e.g. in a store with poor reception.

Multiple users share **one collection**, but each user has their own reading progress.

## 2. Fixed Constraints

| Area | Decision |
|---|---|
| Runtime | .NET 11, Blazor WebAssembly, installable PWA |
| Database | PostgreSQL (current major version), dedicated instance for the app |
| Identity | Keycloak (OIDC), operated separately with its own database |
| Hosting | Docker; TLS is terminated by a reverse proxy |
| Code style | `Reihitsu.Analyzer` (warnings as errors) and `reihitsu-format` (`Reihitsu.Cli`) |
| Code language | **English only**: code, comments, commit messages, documentation, issues |
| UI languages | English (default) and German |
| License | MIT |
| Distribution | Docker image on GitHub Container Registry (`ghcr.io/<owner>/tsundoku`) |

## 3. Architecture

```
┌──────────── Container "tsundoku" (linux/amd64, non-root, port 8080) ────────────┐
│ Tsundoku.Server (ASP.NET Core, .NET 11)                                          │
│  ├─ Static hosting of the Blazor WebAssembly PWA + service worker                │
│  ├─ BFF authentication: OIDC (Keycloak, confidential client) → HttpOnly cookie   │
│  ├─ Minimal APIs        /api/*        (cookie + anti-CSRF header)                │
│  ├─ Sync API            /api/sync/*                                              │
│  ├─ Background services (PeriodicTimer based)                                    │
│  └─ EF Core (Npgsql) → PostgreSQL                                                │
└──────────────────────────────────────────────────────────────────────────────────┘
```

### 3.1 Why this architecture

- **Offline support** requires Blazor WebAssembly; server-side rendering cannot work without a connection.
- **Backend for Frontend (BFF)**: the OIDC flow runs on the server. The browser only holds an `HttpOnly` cookie, no tokens. Client and API share one origin, so no CORS is needed.
- **Single container**: one image hosts the client, the API and the background services.

### 3.2 Projects

| Project | Purpose |
|---|---|
| `src/Tsundoku.Server` | Host, authentication, minimal APIs, background services. Organized by feature folders (`Features/Series`, `Features/Orders`, `Features/Scan`, ...). Hosts the client through its project reference as static web assets (`MapStaticAssets`, fallback to `index.html`) |
| `src/Tsundoku.Client` | Blazor WebAssembly PWA: pages, local store, sync engine, scanner, push |
| `src/Tsundoku.Shared` | DTOs, enums, validation, shared localization resources (the server also needs them for localized push notifications) |
| `src/Tsundoku.Data` | Entities, `DbContext`, migrations, versioning interceptor |
| `tests/Tsundoku.Server.Tests` | xUnit v3, Testcontainers (PostgreSQL), WireMock.Net for external APIs |
| `tests/Tsundoku.Client.Tests` | bUnit |

## 4. Deployment and Operations

### 4.1 Recommended topology

```
Internet ─► Reverse proxy (TLS)
              ├─ app.example.com  ─► tsundoku ──────┐  network: tsundoku-backend
              │                                      └─► tsundoku-db (PostgreSQL)
              └─ auth.example.com ─► keycloak ──────┐  network: keycloak-backend
                                                     └─► keycloak-db (PostgreSQL)
```

- **Two separate PostgreSQL instances.** The identity database must never share an instance, credentials or network with the application database. A compromise of the application must not expose identity data.
- Database containers are only attached to their internal backend network and publish no ports.
- The app talks to Keycloak exclusively via its public URL (`https://auth.example.com`).
- The Keycloak admin console (`/admin`) should be blocked at the reverse proxy or restricted to the local network.
- If the reverse proxy or a tunnel/CDN caches responses, `/service-worker*.js` and `/manifest.webmanifest` must bypass the cache, otherwise PWA updates get stuck.

### 4.2 Keycloak

Documented in `docs/keycloak.md`:

- Keycloak behind a proxy: `KC_HOSTNAME=https://auth.example.com`, `KC_PROXY_HEADERS=xforwarded`, `KC_HTTP_ENABLED=true`, `KC_DB=postgres`.
- Realm `tsundoku`: user registration **disabled**, users are created by an administrator, MFA recommended.
- Client `tsundoku-web`: confidential, standard flow, PKCE (S256).
  - Redirect URI: `https://app.example.com/signin-oidc`
  - Post-logout redirect URI: `https://app.example.com/signout-callback-oidc`
- No roles: every user who can sign in has full access to the shared collection.

### 4.3 Updates

The release workflow publishes `latest` on every push to `main` and semantic version tags for releases. Updating means pulling the new image and recreating the container. Migrations run automatically on startup.

### 4.4 Backup

Documented in `docs/operations.md`:

- Example script that runs `pg_dump -Fc` for **both** databases via `docker exec`, writes timestamped files and removes old backups (retention).
- Restore instructions.
- Backups contain secrets (see [5.3](#53-secrets)) and must be stored in a protected location.

## 5. Configuration and First-Run Setup

### 5.1 Principle

**The container requires exactly one environment variable:**

```
ConnectionStrings__Database=Host=tsundoku-db;Database=tsundoku;Username=...;Password=...
```

Everything else is configured inside the app and stored in the database.

| Setting | Source |
|---|---|
| Keycloak authority, client ID, client secret | First-run setup wizard |
| Public base URL | Detected from the first request, confirmed in the setup wizard |
| AniList API client ID and secret, Google Books API key, time zone | System settings page (`/settings/system`) |
| VAPID key pair for Web Push | Generated automatically on first start |
| ASP.NET Core Data Protection keys | Generated automatically, persisted in the database |
| Forwarded headers | All forwarders are trusted; the container is expected to be reachable only through the reverse proxy |
| Port | Fixed `8080` |
| Time zone | App setting, default `Europe/Berlin` |

Standard ASP.NET Core configuration (environment variables, `appsettings.json`) can still override any value, but is never required.

The system settings page is available to every signed-in user and uses its own endpoint, `GET` and `PUT /api/settings/system`:

- The page sends only the values the user edited, and the server stores only the ones that differ from the current value. A page that has been open for a while therefore does not undo a change made on another device. There is one exception: a new AniList client secret is sent together with the displayed client ID even if the ID was not edited, because AniList issues both as a pair. It replaces a client ID stored in the meantime.
- A setting overridden by the server configuration is shown but locked, and the page says so. Values sent for it are ignored.
- The time zone is selected from the IANA time zones known to the server; other values are rejected.

Settings are stored in the `SystemSetting` table under their configuration key (for example `Oidc:ClientSecret`) and exposed through a configuration provider. The provider has the lowest priority, so every other configuration source overrides stored values. The settings are loaded on startup after the migrations have run. If the database is not reachable yet (for example because its container is still starting), the migration and the loading of the settings are retried with exponential backoff for up to 60 seconds; every attempt is logged without the connection string. Every change written through the settings service reloads them, even if the request is cancelled after the change has been stored, so the loaded configuration never falls behind the database. Change listeners are notified after the settings service has released its lock, and an older state never replaces a newer one. The typed options `OidcOptions`, `GeneralOptions`, `AniListOptions` and `MetadataOptions` are bound to the configuration, so `IOptionsMonitor` sees changes without a restart.

Configuration keys are case-insensitive. The settings service stores known keys in their canonical casing (for example `Oidc:ClientSecret`), treats keys that only differ in casing as the same setting, and a unique index on `lower(key)` prevents duplicates in the database.

### 5.2 First-run setup wizard

1. On startup, the app checks whether the OIDC settings (authority, client ID, client secret) exist. If not, it runs in **setup mode**: every request is redirected to `/setup`. The setup page, the setup API (`/api/setup`), `/health` and the static files of the client stay reachable. Other API requests are answered with `503` and the header `X-Setup-Required`, so an already installed client opens the setup page.
2. The app generates a **one-time setup token** and writes it to the container log. The wizard requires this token (header `X-Setup-Token`), which protects it while no login exists yet. The setup API is anonymous and answers `404` once the setup is complete.
3. The administrator enters the public base URL (prefilled from the request) and the Keycloak settings. The wizard validates them by fetching the OIDC discovery document (redirects are not followed, the response is limited to 1 MB); the issuer must match the authority.
4. On save, the settings are stored and reloaded **without a restart** (database configuration provider with reload token, OIDC options cache invalidation, which also creates a new configuration manager). The app then redirects to the Keycloak login. Of simultaneous submissions only the first is stored; the others get `404` (setup already completed).
5. **Lock-out recovery:** `docs/operations.md` documents an SQL statement that deletes the OIDC settings. After a restart, setup mode is active again.

The authority and the public base URL must use HTTPS. The public base URL is an origin only (scheme, host and optional port, no path, query or fragment). For development and tests against a provider without TLS, `Oidc__RequireHttpsMetadata=false` can be set through the standard configuration; it also allows an HTTP public base URL and is never stored by the wizard.

The public base URL is the canonical address of the app: the redirect URI (`<public base URL>/signin-oidc`) and the post-logout redirect URI (`<public base URL>/signout-callback-oidc`) sent to Keycloak are built from it, independent of the host a request arrived on. Signing in through another address therefore fails. Without a stored public base URL, both URIs are derived from the request (after the forwarded headers).

### 5.3 Secrets

Secrets stored in the database (OIDC client secret, AniList client secret, Google Books API key, AniList user tokens, VAPID private key) are encrypted with ASP.NET Core Data Protection. The system settings service keeps a fixed list of secret keys (OIDC client secret, AniList client secret, Google Books API key) and always encrypts their values, regardless of what the caller requests; other settings can additionally be flagged as secret. A secret that can no longer be decrypted is skipped with a warning that only names its key. The application database must be treated as sensitive, and so must its backups.

Secrets are write-only: the system settings page only learns whether the AniList client secret and the Google Books API key exist. An empty field keeps the stored value, and a new value replaces it. Clearing the AniList client ID removes the client ID and the client secret together, and a checkbox removes the Google Books API key. Everything takes effect on saving.

## 6. Data Model

### 6.1 Common fields

Every synchronized entity has:

| Field | Purpose |
|---|---|
| `Id` | UUID v7; can be generated by the client (offline creation) |
| `Version` | Incremented on every change (optimistic concurrency) |
| `ChangeSequence` | Global monotonic number from a PostgreSQL sequence, assigned in commit order, used as sync cursor |
| `UpdatedAt`, `UpdatedBy` | Audit; `UpdatedBy` is the `AppUser` ID, or empty for changes made by the system |
| `IsDeleted` | Soft delete (tombstone), required to propagate deletions to clients |

`Version` and the audit fields are maintained by an EF Core `SaveChanges` interceptor. The interceptor converts deletes into soft deletes, and a global query filter hides tombstones from regular queries. `Version` is the concurrency token, so saving a change based on an outdated version fails, and so does deleting an entity based on an outdated version.

`ChangeSequence` is assigned by the database: every synchronized table has a `BEFORE INSERT OR UPDATE` row trigger that calls the shared function `set_change_sequence()`. The function first takes a transaction-scoped advisory lock (`pg_advisory_xact_lock`) with a fixed key and then sets `change_sequence := nextval('change_sequence')`. The lock is held until the transaction commits, so transactions that change synchronized entities are serialized and the order of the change sequence equals the commit order. Without this, a transaction could draw a smaller value but commit after a client has already pulled a larger one, and the client would miss the change. EF Core never writes the column and reads the assigned value back on every save. A migration that creates the table of a synchronized entity must add the trigger (`migrationBuilder.CreateChangeSequenceTrigger(table)`); an integration test fails if a synchronized table has no trigger.

The trigger takes the lock only at the first write. The execution of a command (see [9](#9-offline-support)) therefore takes the same lock at the start of its transaction, before its first read (`Database.AcquireChangeSequenceLockAsync()`), so its checks and version comparisons cannot be outdated by a simultaneous writer. Any other code that reads and then changes series, editions, volumes, orders, order items, reading progress, read overrides or unresolved scans has to do the same. `ExecuteWithChangeSequenceLockAsync` runs such an operation and repeats it if the database aborts it because of a deadlock with a writer that has not taken the lock first.

`ExecuteUpdate` and `ExecuteDelete` bypass the interceptor and must not be used on synchronized entities: the trigger still assigns a new `ChangeSequence`, but `Version`, the audit fields and the soft delete are skipped.

Synchronized entities must not use owned types, and every relationship whose principal is a synchronized entity uses `DeleteBehavior.ClientNoAction`; the model enforces both. EF Core applies delete behaviors when an entity is marked as deleted, before the interceptor turns the delete into a soft delete, so cascading or nulling foreign keys would change the dependents of a tombstone. Deleting a principal therefore never touches its dependents: the domain logic tombstones children explicitly.

Tables and columns use snake_case names. Migrations live in `Tsundoku.Data` and are applied automatically on startup.

### 6.2 Entities

| Entity | Fields |
|---|---|
| `Series` | `AniListMediaId` (unique), `Type` (`Manga` / `LightNovel`), `TitleRomaji`, `TitleEnglish` (optional), `TitleNative` (optional), `CoverImageId` (optional), `AniListVolumeCount` (optional), `PublicationStatus` (optional; `Releasing` / `Finished` / `NotYetReleased` / `Cancelled` / `Hiatus`) |
| `Edition` | `SeriesId`, `Name` (e.g. "German edition"), `Language` (`De` / `En`), `Publisher` (optional), `IsSpecialEdition` |
| `Volume` | `EditionId`, `Number` (decimal, supports e.g. 2.5), `Label` (optional), `Isbn` (unique, optional; ISBN-13 digits without separators, with the prefix 978 or 979 and a valid check digit), `ReleaseDate` (optional), `ListPrice` (optional), `CoverImageId` (optional), `Status` (`NotOwned` / `Wishlist` / `Ordered` / `Received`), `ReceivedAt` (optional) |
| `Order` | `Shop`, `OrderDate`, `Url` (optional; an absolute `http` or `https` address), `OrderNumber` (optional) |
| `OrderItem` | `OrderId`, `VolumeId`, `Price` (EUR, optional), `ExpectedDeliveryDate` (optional), `IsCancelled`, `DeliveredAt` (optional; empty until the delivery) |
| `AppUser` | `KeycloakSubject`, `DisplayName`, `Culture`, `AniListUserId` (optional), `AniListUserName` (optional), `AniListAvatarImageId` (optional, a `CoverImage`), `AniListTokenEncrypted` (optional), `AniListTokenExpiresAt` (optional); the AniList fields are empty if no account is linked |
| `ReadingProgress` | `UserId`, `AniListMediaId` (unique per user), `ProgressVolumes`, `ProgressChapters`, `ListStatus` (optional; `Current` / `Planning` / `Completed` / `Dropped` / `Paused` / `Repeating`), `SyncedAt` |
| `VolumeReadOverride` | `UserId`, `VolumeId`, `IsRead` |
| `CoverImage` | `ContentType`, `Data` (bytea), `Source` (download URL, empty for uploads) |
| `PushSubscription` | `UserId`, `Endpoint`, `P256dh`, `Auth` |
| `UnresolvedScan` | `Isbn` (not unique), `ScannedAt`, `UserId` (who scanned the book), `ResolvedVolumeId` (optional; the volume that got the ISBN) |
| `VolumeSuggestion` | `EditionId`, `Isbn`, `Title`, `Number`, `ReleaseDate`, `Source`, `State` (`Open` / `Accepted` / `Dismissed`) |
| `NotificationLog` | `UserId`, `Kind`, `ReferenceId`, `SentAt` (unique per user/kind/reference) |
| `CommandLog` | `CommandId`, `AppliedAt` (idempotency of offline commands) |
| `MetadataCacheEntry` | `Isbn`, `Content` (result of a metadata lookup as JSON), `ExpiresAt` |
| `SystemSetting` | `Key`, `Value`, `IsSecret` |

There is exactly one shared collection, so no collection entity is needed.

The uniqueness of `Isbn` and `AniListMediaId` ignores tombstones, so a deleted series can be added again as a new one. The ISBNs of its volumes only become available again when the volumes are tombstoned as well, which the command deleting the series or edition has to do. Enum values are stored as text, using the names of the enum members (for example `De` and `En`).

An order is created together with its items and has at least one of them. The address of an order is shown as a link, so other schemes than `http` and `https` are rejected. Deleting a volume, alone or with its edition or series, tombstones its order items in every state. The order itself stays, even without items. Deleting an order tombstones its items in every state as well. The volumes stay, and their status follows [7.1](#71-volume-status).

`SystemSetting` is never synchronized to clients; only the value of the time zone is returned with the change feed (see [9](#9-offline-support)). It does not derive from the common base entity, and `Key` is its primary key. The system settings page reads the non-secret values through its own endpoint (see [5.1](#51-principle)).

`MetadataCacheEntry` is never synchronized to clients either. It does not derive from the common base entity, and `Isbn` is its primary key (see [8.2](#82-metadata-lookup-by-isbn)).

Two users may link the same AniList account, so `AniListUserId` is not unique.

`ReadingProgress` is only stored for media of the collection. Its uniqueness ignores tombstones, so an entry that returns to the AniList list gets a new row. `ListStatus` is empty if AniList returns no status or an unknown one. `SyncedAt` is the time of the synchronization that last changed the progress: an unchanged entry is not written, because every synchronization would otherwise send the complete progress to all clients again.

A user has at most one `VolumeReadOverride` per volume, not counting tombstones. Removing it returns to the read state from AniList (see [7.2](#72-read-state-per-user)). It is tombstoned together with its volume, also if the edition or series is deleted, and stays when the user unlinks AniList.

An `UnresolvedScan` is open as long as it has no `ResolvedVolumeId` and is no tombstone: dismissing a scan deletes it. Every user sees, resolves and dismisses the open scans of all users. Two devices can record the same ISBN without knowing about each other, so the client shows one entry per ISBN and resolves or dismisses all its open scans together. Deleting a volume leaves the scans it has resolved as they are.

Cover images are stored in the database: they are included in backups, available offline, and no hotlinking to third parties is needed. Allowed are JPEG, PNG and WebP images of up to 5 MB; the type is taken from the signature of the file, not from the declared media type. SVG is excluded because it can contain scripts. The avatars of the linked AniList accounts are stored and served as `CoverImage` as well.

`GET /api/covers/{id}` serves a cover with its ID as `ETag` and `Cache-Control: private, max-age=31536000, immutable`. A browser can keep it that long because a stored image never changes: a new cover is always a new `CoverImage` with a new ID.

`PUT /api/covers/{id}` stores the image in the request body as cover, with an ID (UUID v7) generated by the client. A repeated upload is harmless: if the ID already exists with the same data, the answer is `204`. An ID that belongs to another image or to a tombstone is answered with `409`, and the stored data stays as it is. The upload only stores the image; assigning it to a series or volume is a command that refers to the ID. The cover of a series and of a volume has a command of its own (`SetSeriesCover`, `SetVolumeCover`), which assigns, replaces or removes it, so changing the other values keeps the cover.

Three answers to an upload are permanent: `409` (the ID belongs to another image or a tombstone), `413` (larger than 5 MB) and `415` (no supported image). The client then does not repeat the upload and drops the command that assigns the cover. Because this command carries nothing else, no other change is lost, and the previous cover stays. The user is told which cover was not accepted and why (see [9](#9-offline-support)). Every other failure is temporary, and the upload is repeated.

The client scales a chosen JPEG, PNG or WebP image above 5 MB down in the browser, to at most 1600 pixels per edge, and uploads the result as JPEG. An image of up to 5 MB is uploaded unchanged. A file above 50 MB is refused, because the browser holds it in memory while it is scaled down.

When a series is created from an AniList search result, the client first stores the cover with `PUT /api/anilist/covers/{size}/{fileName}/{id}` and then sends the command that refers to its ID. The request has no body: the server takes the image from the cache of the search covers or downloads it (see [8.1](#81-anilist-graphql-read-only)). An existing series gets the cover from AniList in the same way, after its medium was looked up (see [8.1](#81-anilist-graphql-read-only)). The ID follows the same rules as for an upload: a repeated request is answered with `204`, an ID that belongs to another image or to a tombstone with `409`.

The cover the metadata lookup finds for an ISBN is stored in the same way with `PUT /api/metadata/covers/{isbn}/{id}` and then assigned to a volume with `SetVolumeCover` (see [8.2](#82-metadata-lookup-by-isbn)). The ID follows the same rules.

## 7. Domain Rules

### 7.1 Volume status

```
NotOwned → Wishlist → Ordered → Received
```

- **Pre-ordered** is not a status but derived: `Status == Ordered` and `ReleaseDate` is in the future, which means after today in the configured time zone. On its release date the volume is ordered. This is derived whenever the volume is displayed and never stored.
- A volume is **missing** if it is neither received nor ordered (`NotOwned` or `Wishlist`). A series has missing volumes if at least one of its recorded volumes is missing.
- An order item is **open** if it is neither cancelled nor delivered. A series has open orders if at least one of its volumes has an open order item.
- A volume is **released this week** if it is `Ordered` and its release date is in the week from Monday to Sunday that contains today in the configured time zone. The week starts on Monday in every language.
- A delivery is **overdue** if its order item is open, the expected delivery date is before today in the configured time zone, and the volume is not `Received`. An item without an expected delivery date is never overdue.
- An order is **completed** when all its items are delivered or cancelled, so also if it has no items. Its total price is the sum of the known prices of the items that are not cancelled.
- Adding a volume to an order sets it to `Ordered`. A received volume cannot be added to an order.
- Marking a volume as received (scan or manual) sets `Received` and `ReceivedAt`, and sets `DeliveredAt` on its open order item to the same point in time. This is the time of the action on the device, also if the command reaches the server later, but at most the time of the server, so that a fast clock cannot create a receipt in the future.
- If a volume has several open order items, receiving it delivers the one that was added first. The others stay open. Marking a volume as received that is already received does not deliver a further item.
- `ReceivedAt` belongs to the `Received` status: setting `Received` again keeps it, and leaving `Received` clears it.
- Changing `Received` back to `Ordered` reopens the order item that this receipt completed. Every other manual status change leaves the order items as they are.
- Undoing a receipt made by scanning restores the previous status and reopens the order item that this receipt delivered, whatever the previous status was. This is only possible if the server has confirmed that the scan itself received the volume, based on its current status. If the volume had been changed elsewhere before the scan without the client knowing it, or if this is uncertain because an answer was lost, the undo is not offered: it could revert the receipt of somebody else. The same applies to a scan after an undo whose answer was lost. The undo is no longer offered either once the client knows that the volume was set back or received again after the scan. An undo that is waiting in the outbox is sent in any case: last write wins, also over a later receipt of somebody else (see [9](#9-offline-support)). As long as the client does not know about such a change, last write wins (see [9](#9-offline-support)). The status can still be changed manually.
- Cancelling an order item resets a volume that is `Ordered` to `Wishlist`, unless another open order item exists for it. A volume with any other status keeps it.
- Deleting an order treats each of its open items like a cancelled one: a volume that is `Ordered` becomes `Wishlist`, unless an open item of another order exists for it. A volume with any other status keeps it.
- An order can be deleted in every state. The volumes of its delivered items keep their status and `ReceivedAt`, and the volumes of its cancelled items keep their status.
- A delivered order item cannot be cancelled. For a return, the volume is first set back to `Ordered`, which reopens the item.
- A volume can be set to `Received` without an order (e.g. bought in a store).
- Assigning the ISBN of an unresolved scan also receives the volume if it is not received yet, with the time of the confirmation, because the book is at hand (see [8.4](#84-barcode-scanner)). The receipt follows the answer to the assignment. If the app is closed before this answer, the scan stays open and the volume can be received from there. Undoing this receipt restores the status and keeps the ISBN, a volume created by the assignment, and a cover and a release date added by it. A volume that is already received only gets the ISBN and the values of the lookup it lacks (see [8.4](#84-barcode-scanner)), and keeps `ReceivedAt`.

### 7.2 Read state (per user)

Users track both volumes and chapters on AniList. Read state is resolved per user and volume. The first matching rule decides:

1. A `VolumeReadOverride` exists → use it.
2. AniList list status is `COMPLETED` or `REPEATING` → read. A user who reads a series again has read all of it before, so no volume is marked as currently reading.
3. `ProgressVolumes >= 1` and `Volume.Number <= ProgressVolumes` → read. Volume 0 is therefore not read before the first volume.
4. List status is `CURRENT` and `Volume.Number == ProgressVolumes + 1` → **currently reading**.
5. Otherwise → unread. This includes every volume of a user without progress and override.

Users set and remove only their own overrides; the server rejects a command for another user.

Read state belongs to the series (AniList media), so it applies to all editions (e.g. German and English).

## 8. Integrations

### 8.1 AniList (GraphQL, read-only)

- **Search** (`Page { media(search, type: MANGA, format_in: [MANGA, NOVEL, ONE_SHOT]) }`) is used to create series with titles, cover, volume count and publication status. `GET /api/anilist/search?query=` returns the 20 best matches without paging. If AniList has no romanized title, the English one, or else the native one, is stored as `TitleRomaji`, which is required; results without any title are not offered. The format determines the `Type`: `NOVEL` becomes `LightNovel`, `MANGA` and `ONE_SHOT` become `Manga`.
- **Lookup by ID:** `GET /api/anilist/media/{id}` returns a single medium in the format of a search result, or `404` if AniList does not know it. It provides the current cover of the medium an existing series is linked to; the title is not used for this, because users can change it.
- **Covers of search results** are served by Tsundoku itself, so that the browser neither contacts AniList nor needs an exception in the Content Security Policy. The search response refers to `GET /api/anilist/covers/{size}/{fileName}`. The server builds the address on AniList from these two parts, so only covers of AniList can be requested. The images are validated like stored covers (see [6.2](#62-entities)). An invalid size or file name is answered with `404`, a failed download or an invalid image with `502`. The server downloads a cover on first use and keeps it in a memory cache of up to 50 MB, which is empty after a restart; simultaneous requests share one download. Browsers may keep a cover for 30 days. Creating a series from a search result and taking the cover from AniList for an existing series store the cover with `PUT /api/anilist/covers/{size}/{fileName}/{id}`, which takes it from this cache if possible instead of downloading it again and reports an invalid path and a failed download in the same way.
- **OAuth per user** (authorization code grant): `https://anilist.co/api/v2/oauth/authorize`, callback `/api/anilist/callback`. The API client is registered by the administrator, see `docs/anilist.md`.
  - `POST /api/anilist/link` creates a random `state` and returns the address at AniList. The `state`, the user and the redirect URL are kept as a pending link in an encrypted cookie (`HttpOnly`, `Secure`, `SameSite=Lax`), which is valid for 15 minutes. Without an API client the answer is `409`.
  - The callback accepts a return only if its `state` matches the cookie, and takes the user from the cookie. It exchanges the code for the access token, requests ID, name and avatar of the account and stores them with the encrypted token and its expiry. It always redirects to `/settings` with one of the outcomes `Linked`, `Denied`, `InvalidState` or `Failed`. After a failure, an existing link stays as it is. AniList has 60 seconds to provide token and account.
  - Name and avatar are a snapshot from the time of linking. An avatar that cannot be used or takes longer than 10 seconds is left out.
  - `GET /api/anilist/link` returns name, avatar and expiry, never the token. Linking again replaces the account, also by another one.
  - `DELETE /api/anilist/link` unlinks after a confirmation in the app. It removes the account data, the token, the avatar and the reading progress of the user from Tsundoku only; the user can revoke the access at AniList.
  - Linking another account deletes the reading progress of the previous one. Linking the same account again keeps it.
- AniList access tokens are valid for **one year and cannot be refreshed**. The token expiry is stored and users are reminded before it expires.
- A background service synchronizes the reading progress of all linked users **hourly** and when the server starts. Users can trigger a manual sync.
  - The server reads the complete manga list of the user, with one request per 500 entries. Entries for media of the collection are added or, if volumes, chapters or status have changed, updated. Progress is deleted if its entry is no longer on the list or its series was deleted. If the list cannot be read completely, nothing changes.
  - If AniList rejects the access token (`401`, or `400` with the message `Invalid token`), or the stored token cannot be decrypted, the link is marked as expired. The progress stays, and the user is left out until the account is linked again.
  - If AniList limits the rate, the hourly run ends and the remaining users follow with the next one. Any other failure only affects one user.
  - `POST /api/anilist/sync` synchronizes the signed-in user at once and answers `204`. It is limited to one synchronization per user every 60 seconds (`429` with `Retry-After`). Without a usable link the answer is `409`, which does not count for this limit. Failures of AniList are answered like the ones of the search, also if the synchronization takes longer than 90 seconds. A button on `/settings` starts it. After a success the app pulls the changes, so the new progress is visible at once.
- Rate limits are respected (throttling, honoring `Retry-After`, batched queries). A request answered with `429` is retried after `Retry-After` (60 seconds if the header is missing), at most three times, as long as the wait and one further attempt fit into the 90 seconds a request may take in total. All requests pause while a limit is active, also when `X-RateLimit-Remaining` reaches 0. If the limit lasts longer, the search, the lookup by ID and the manual sync answer `503` with `Retry-After`; they answer `502` for any other failure of AniList.

### 8.2 Metadata lookup by ISBN

`GET /api/metadata/isbn/{isbn}` returns title, series, volume number, publisher, release date and cover address of an ISBN-13. The answer is `200` with the result, `400` if the ISBN is invalid, `404` if no provider knows the ISBN, or `502` if there is no result and at least one provider has failed.

Providers are queried in this order. A provider that has no result, fails or does not answer within 10 seconds is followed by the next one. The first result determines all values except the cover. The covers of Open Library are larger than the ones of Google Books, so the following providers are asked as well until Open Library has returned a cover, and only their cover address is taken over: the one of Open Library if it has a cover, otherwise the first one found. If the cover of Open Library replaces a smaller one, the address of the smaller one is kept as a fallback. If none has one, or a provider fails meanwhile, the result stays as it is:

1. **Deutsche Nationalbibliothek (DNB) SRU**: `https://services.dnb.de/sru/dnb?version=1.1&operation=searchRetrieve&query=num%3D{isbn}&recordSchema=MARC21-xml`. No API key. Provides title, series and volume number, publisher and publication date. Series and volume number are read from MARC 490/800/830 or, because most manga records only have them there, from the title in MARC 245. Best source for German editions, but without covers.
2. **Google Books**: `https://www.googleapis.com/books/v1/volumes?q=isbn:{isbn}`. API key optional, but Google currently rejects every request without one. This counts as no result and not as a failure.
3. **Open Library**: `https://openlibrary.org/isbn/{isbn}.json`, covers from `https://covers.openlibrary.org/b/isbn/{isbn}-L.jpg`.

Google Books and Open Library only name the series within the title or subtitle. Series and volume number are therefore a proposal the user confirms. An ISBN that belongs to several volumes, such as the one of a box, has no volume number and no release date of a single volume. How the proposal is made is described in [8.4](#84-barcode-scanner).

The release date consists of a year with an optional month and day, because most sources do not know the day and it must not be invented. The cover address is the one at the source, which the browser cannot load because of the Content Security Policy.

**Covers** of the lookup are therefore served by Tsundoku itself. The cover is shown with the proposal and stored for a volume that is created from it. An existing volume only gets it with its ISBN if it has none; a cover it has is never replaced, and neither is one the user has chosen that is not uploaded yet (see [8.4](#84-barcode-scanner)). Both endpoints take the address from the server's own lookup, never from the client:

- `GET /api/metadata/covers/{isbn}` returns the image. Browsers may keep it for one day, because a later lookup can find the cover at another source.
- `PUT /api/metadata/covers/{isbn}/{id}` stores the image under an ID generated by the client, so that a command can refer to it (see [6.2](#62-entities)). The request has no body.

An invalid ISBN is answered with `400`, as is an ID that is no UUID v7. Without a cover the answer is `404`, or `502` if a provider has failed. If the cover of Open Library cannot be downloaded or is invalid, both endpoints use the smaller one of the lookup instead. Only if there is none, or if it fails as well, the answer is `502`. The images use the same memory cache as the covers of AniList (see [8.1](#81-anilist-graphql-read-only)) and are validated like stored covers.

Open Library redirects to the Internet Archive, which keeps its covers. The server only follows redirects to `archive.org` and its subdomains, only over `https` with the default port, and at most 3 per download. Any other redirect is a failed download, so that no source can direct the server to a host only the server can reach.

Results are cached in the database for 30 days. Not cached are a lookup without a result, because announced volumes are added at any time, and a result that was only found after another provider had failed, because it can be poorer than the one of the failed provider. A result without a cover of Open Library is not cached either if a provider failed while the cover was searched, so the next lookup searches again and can find a larger one. A result with a cover of Open Library is cached even if the provider of a smaller one failed meanwhile; it then has no fallback.

### 8.3 New volume detection

A nightly background service searches for new volumes per edition: DNB by series title and publisher for German editions, Google Books for English editions. Hits with a volume number higher than the highest known volume become a `VolumeSuggestion` and trigger a notification. Suggestions are always confirmed by a user, never applied automatically.

### 8.4 Barcode scanner

- ZXing compiled to WebAssembly (`zxing-wasm`), vendored as a static JavaScript module (with version and license notice), so no npm build pipeline is required. It is loaded only when the scanner is used.
- Recognizes EAN-13 / ISBN-13 (prefix 978/979); price add-on codes are ignored. Repeated reads of an ISBN count as one scan until it has not been read for 2 seconds.
- iOS compatibility: `playsinline` video, `facingMode: environment`, camera started by a user gesture, works in the installed PWA.
- The camera stops when the app goes to the background and is started again with a tap.
- A button switches the light of the camera where the device supports it.
- If the permission or the camera is missing, a message explains the reason and what to do.
- **Receive mode**:
  - Known ISBN: the volume becomes `Received` at once, without waiting for the server, so a pile of books can be scanned one after another. The cover is shown, a sound is played on every device, and the device vibrates where this is supported. There is no setting for it.
  - Volume that is already received: a notice with a sound of its own; nothing is changed.
  - A list shows the volumes received by scanning. Each receipt can be undone, unless the current receipt of the volume may be the one of somebody else (see [7.1](#71-volume-status)).
  - Scans and receipts are stored on the device and sent as soon as the server can be reached, also after a restart of the app (see [9](#9-offline-support)). Until then the result and the list say that they are not sent yet. Scanning a book again whose receipt is waiting changes nothing.
  - A receipt that the server rejects is reported with another sound, at the result and in the list.
  - Unknown ISBN: the scan is stored as `UnresolvedScan` at once, online and offline, unless the ISBN already has an open one. While online, the metadata lookup proposes a volume, and confirming it assigns the ISBN, receives the volume and then resolves the scan, in this order (see [7.1](#71-volume-status)). The scan can also be assigned later from the list, or dismissed.
  - Scanning a known ISBN also resolves its open scans, for example because the ISBN was entered on the page of the volume in the meantime. This applies to a volume that is already received as well.
- **Proposal for an unknown ISBN**: only what is unambiguous is preselected, because one tap assigns and receives. Everything else is listed, and the user chooses. A search across the titles of all series finds the editions that are not listed.
  - Series: preselected if exactly one series has the looked-up title, ignoring case, diacritics, width and punctuation. Series whose title contains the looked-up one or the other way round, or shares a word of at least four letters with it, are only listed, in this order and then by the number of shared words. The type is part of every entry, because a manga and the light novel it is based on often have the same title and the lookup does not know the type.
  - Edition: preselected if exactly one fits. The group of the ISBN tells the language: German for `978-3`, English for `978-0`, `978-1` and `979-8`, and none for any other group. Editions of the looked-up publisher are preferred, then regular ones to special ones. An edition of another publisher is never preselected.
  - Volume: the one with the looked-up number if it has no ISBN, or a new one if the number is not recorded. Nothing is preselected if several volumes have the number or if its volume has another ISBN, which the page mentions.
  - An existing volume also gets the cover and, if the source knows the day, the release date with the ISBN if it has none. A cover the user has chosen counts as the one of the volume, also while it waits for its upload. The form says so before. Values the volume has never change, and a cover the app could not show is not taken over. If the cover cannot be stored, the ISBN is assigned all the same, and the result says so.
  - A created volume gets the number, the ISBN, the cover and, if the source knows the day, the release date. If the cover cannot be stored, the volume is created without it, and the result says so. Series and editions are not created here.
- **Check mode**: shows "Owned", "Ordered / Pre-ordered", "Missing" or that no volume has the ISBN. Because a volume can be recorded without an ISBN, the last case comes with a hint and a link to the search of the collection. For a known volume, all missing volumes of its series are listed by edition, starting with the scanned edition and including the scanned volume if it is missing. The mode only reads the local store, changes nothing and gives no sound or vibration. Works completely offline.

### 8.5 Web Push

- VAPID via the `WebPush` NuGet package; the key pair is generated on first start.
- The service worker handles `push` and `notificationclick`.
- On iOS, Web Push only works for PWAs added to the home screen. Permission is requested from a user gesture on the settings page.
- Notifications are localized in the user's language.

### 8.6 Notification triggers

All schedules use the configured time zone.

| Trigger | Schedule |
|---|---|
| Ordered volume is released this week / today | Mondays 08:00 and on release day |
| Expected delivery date has passed and the volume is not `Received` | Daily |
| New volume suggestion | After the nightly detection run |
| AniList token expires within 14 days | Daily check |

`NotificationLog` guarantees that every notification is sent only once.

## 9. Offline Support

- **Local store:** IndexedDB holds a complete copy of the collection, cover images and the command outbox. Accessed through a small own JavaScript module wrapped by a C# service. It also holds the signed-in user (ID, display name and culture, no token), so the app starts from it and shows the whole collection without a connection. With a connection, the stored collection is shown first and then brought up to date. Signing out removes all local data; an expired session does not. If changes are waiting to be sent, signing out asks first and names their number, because they are lost. Signing out needs a connection, because only the server can end the session, and is disabled while offline.
- **Pull:** `GET /api/sync/changes?since={cursor}&database={databaseId}` returns all changed entities (including tombstones) and a new cursor (the highest `ChangeSequence` returned). Because change sequences are assigned in commit order (see [6.1](#61-common-fields)), no change can appear later with a value below a cursor a client has already received. The feed contains series, editions, volumes, orders, order items, the reading progress, the read overrides and the unresolved scans of all users, and the users themselves. Of a scan it does not contain who made it. Of a user it only contains ID, display name and avatar (the ID of the image) besides the version and the deletion mark. The display name can be the subject of the identity provider if the provider sends no name. Cover images are not part of the feed: their data, also the one of an avatar, is requested separately (see [6.2](#62-entities)). It is read from one database snapshot, so a cursor never skips a change committed while the feed was read. Every response also contains the configured time zone, so all clients agree on the current date, and the identifier of the database (`DatabaseId`), which the client sends with the next pull. Sync runs on startup, when the app becomes visible, when the connection returns, and periodically.
- **Restored server:** after the server was restored from a backup, the cursor of a client belongs to changes the server no longer has. The server then returns the whole collection and marks the response as complete (`IsComplete`), and the client replaces its copy instead of merging. It does so if the `DatabaseId` is another one, which is the case for every [restore](operations.md#restore), because a backup is restored into a new database, or if the cursor is above the last change sequence. One gap remains: a server whose data directory was set back to an earlier snapshot keeps its `DatabaseId`, so this is only noticed while its change sequence is below the cursor.
- **Push:** `POST /api/sync/commands` uploads **intent-based commands** (`MarkVolumeReceived`, `SetVolumeStatus`, `SetVolumeCover`, `SetSeriesCover`, `SetVolumeReadOverride`, `CreateOrder`, `UpdateOrder`, `DeleteOrder`, `AddOrderItem`, `UpdateOrderItem`, `CancelOrderItem`, `UpdateVolume`, `CreateUnresolvedScan`, `ResolveUnresolvedScan`, `DismissUnresolvedScan`, ...). Every command carries a `CommandId` (idempotency) and a `BaseVersion`. Image data is not part of a command: the outbox uploads an image with `PUT /api/covers/{id}` before the command that refers to its ID, and the ID makes this upload idempotent (see [6.2](#62-entities)). A command that refers to a cover the server has not stored is `Rejected`. A cover from AniList is stored before the command as well, but as part of the online-only flows that add a series or take the cover for an existing one, not by the outbox. The cover of the metadata lookup can also only be stored online (see [8.2](#82-metadata-lookup-by-isbn)). Each command returns one of four results: `Applied`, `Duplicate` (already applied before), `Conflict` (applied over a newer change) or `Rejected` (not applied, with a reason such as an invalid value or a duplicate ISBN). A bulk change consists of several commands in one request. Each command is atomic, the request is not: a rejected command does not affect the others. Resolving a scan is therefore rejected if the volume does not have its ISBN, so that the scan stays open if the assignment before it was rejected.
- **Outbox:** every command is stored on the device before it is sent and stays there until the server has answered. Its change is visible at once, also after a restart without a connection.
  - *Order:* commands are sent in the order of the actions, several in one request.
  - *Repetition:* without an answer, the commands are sent again after 5 seconds, and the delay doubles up to 5 minutes. A returning connection and a new change try at once. While the device is offline, nothing is repeated.
  - *Results:* an applied command, a duplicate and a conflict count as saved. Every answer is followed by a pull, which is repeated until it succeeds. It replaces the commands by the state of the server.
  - *Unreadable commands:* `400` can mean that the server cannot read a command, for example one stored by an older version of the app. The commands are then sent one by one. A command answered with `400` is only given up if the server answers an empty request. Otherwise something between the app and the server refuses everything, and the commands stay.
  - *Refusals:* a rejected change is undone. The page that made it says so. If this page is no longer shown, or the answer comes with a later attempt, a notice on every page names the entry and the reason until the user closes it, also after a restart. A resolution of a scan that somebody else has dismissed in the meantime is not reported, because nothing is left to do.
  - *Covers:* the image is stored with its command and uploaded beside the other changes, which never wait for it. A failed upload is repeated with a delay of its own, which goes through all waiting images, so an image that always fails does not hold up the others. After the upload, the image is removed from the device and the command is sent. A permanent refusal (see [6.2](#62-entities)) drops the command and is reported. Until the upload, the previous cover is shown with a hint. A cover that is not uploaded yet is dropped without a notice if the user chooses or removes the cover again or deletes the volume or the series.
  - *Several tabs:* each tab sends its own changes and the ones it has found at its start. A change sent twice is answered as a duplicate.
  - *Without storage:* if the browser cannot store a change, it is sent from memory, and the notice warns as long as it is waiting.
- **Conflicts:** last write wins, conflicts are logged. A command conflicts if its `BaseVersion` differs from the current version of the entity. The exception is a deletion, which stands: a later change to a deleted series, edition, volume, order, order item or read override, and adding something below it, ordering a deleted volume or setting its read state, is rejected and logged, and nothing is restored. Intent-based status commands rarely conflict.
- **Client data access:** pages **always read from the local store** and **always write through the outbox**. The client data layer is designed this way from milestone M1 on, so M5 extends it instead of retrofitting offline support.
- **Persistence:** request `navigator.storage.persist()`; recommend installing the PWA, because browsers (especially Safari) may evict storage of non-installed sites.
- **Expired session while online:** show a notice, redirect to the Keycloak login, then flush the outbox. The outbox is never lost.
- **Online-only features:** AniList search, taking the cover of a series from AniList, metadata lookup, assigning the ISBN of an unresolved scan (recording and dismissing it are possible offline), AniList linking, the manual sync of the reading progress, push setup, system settings, signing out. They are visibly disabled while offline.

## 10. User Interface

Mobile-first layout: bottom navigation on phones, side navigation on desktop. No component library: the UI uses plain Blazor components and plain CSS (`wwwroot/css/app.css`) with a light and a dark theme that follow the system setting.

The app bar shows the number of changes that are waiting to be sent. A notice above the page reports changes that were not saved and that no page has shown, each with the entry, a link to it and the reason, until it is closed (see [9](#9-offline-support)). Its button is locked for a moment after it has appeared or changed. A page treats a change the server has not answered yet as done.

| Route | Content |
|---|---|
| `/` | Dashboard: releases this week, overdue deliveries, unresolved scans, volume suggestions, sync status. Releases this week: the volumes with cover, title, edition and release date, starting with the earliest; an entry opens the volume. Overdue deliveries: every overdue order item with cover and title of its volume, edition, shop and expected delivery date, starting with the longest overdue; an entry opens the order. Unresolved scans: every ISBN that still has to be assigned, with the date of the scan and a hint if the scan is not sent yet or was rejected, starting with the newest; an entry opens its assignment on `/scan`. Sections without entries are hidden; if there are none at all, a text says that there is nothing to do |
| `/series` | Collection overview: cover, title and the received and total number of volumes per language; search across all titles, filters (type, language, has missing volumes, has open orders), button that adds a series. With a selected language, the filters for missing volumes and open orders only regard this language. Search and filters are kept until the app is reloaded or closed. The series are shown as a list on phones and as a grid on wider screens |
| `/series/new` | AniList search → first edition → number of volumes. Nothing is stored before the last step, which creates the series with its cover, edition and volumes 1..n (at most 500 at once) together. Selecting a series that already exists opens it. If the cover cannot be loaded, the user can try again or create the series without it |
| `/series/{id}` | Header with cover, titles, type, volume count according to AniList, publication status and AniList link; a missing volume count or publication status is left out. Edits type, titles, volume count and publication status of the series, and deletes it with all its editions and volumes after a confirmation, which then opens the collection overview. A form of its own changes the cover: it can be uploaded, taken from AniList with one tap (the current cover of the linked medium, without a preview), replaced and removed. This is saved immediately, also if the user leaves the page in the meantime. An uploaded photo above the size limit is scaled down before the upload. Until the upload, the previous cover is shown with a hint; a refusal after leaving the page is reported by the notice. One section per edition with a volume grid: status (color/icon; a pre-ordered volume has its own icon and text instead of the ones of `Ordered`), per-user read state: the avatars of the users who have read the volume, and set apart from them a book icon with the avatar for every user who is currently reading it. A letter replaces a missing avatar. The tooltip and the text for screen readers name the users. A selection mode selects volumes across editions to set any status at once and to order them. Ordering them opens `/orders/new` with the selected volumes; received ones are left out, and the form says how many. Adds the next volume with one tap or a range of volumes (at most 500 at once, existing numbers are skipped). Adds an edition with its volumes 1 to n (at most 500 at once), edits an edition, and deletes it with all its volumes after a confirmation. The confirmations for deleting the series and an edition mention the number of order items deleted with them, if there are any. Buttons that send a change are locked for a moment after the page was opened or its controls were replaced (for example by opening or closing a form), so that a double tap does not trigger a button that has just appeared |
| `/volumes/{id}` | Cover, series, edition, status (pre-ordered instead of ordered before the release) with the date of receipt, and all other values of the volume. Edits number, label, ISBN, release date and list price, and sets any status. The ISBN can also be scanned: it is saved after a confirmation, which names the ISBN it replaces, and an ISBN another volume has is refused. This does not resolve an unresolved scan of the ISBN, because that book may still have to be received. A chosen cover is saved immediately, independent of the form for the other values and also if the user leaves the page during the upload; a photo above the size limit is scaled down before the upload. Until the upload, the previous cover is shown with a hint; a refusal after leaving the page is reported by the notice. A cover can be replaced and removed. Deletes the volume after a confirmation, which mentions the number of order items deleted with it, if there are any, and then opens its series. Buttons that send a change are locked for a moment as on the page of a series. The order history shows shop, date, price and state of the item for every order of the volume, starting with the newest, and links to the order. A list shows the read state of every user. Below it, the signed-in users choose their own one: from AniList, read or unread |
| `/orders` | List of the orders, starting with the newest: shop, date, total price (marked if prices are missing) and progress of the delivery. "x of y delivered" counts the items that are not cancelled; cancelled items are counted separately and only shown if there are any. A button creates an order. A filter shows open, completed or all orders. It starts with the open ones and is kept until the app is reloaded or closed. The orders are shown as a list on phones and as a grid on wider screens |
| `/orders/new` | Creates an order with volumes from any number of series. Shop (with the shops of earlier orders as suggestions), date (today by default), link and order number. A search across the titles of all series and the names of their editions shows a volume grid per matching edition, at most 10 editions at once, without received volumes; a tap adds or removes a volume. Every volume is part of the order at most once and shows its status, so that one that is already ordered is recognizable. Price and expected delivery date can be changed per volume; they default to the list price and to the release date if it is after today; an earlier one would make the delivery overdue at once. The volumes selected on the page of a series are already part of the order. A volume that is received or deleted in the meantime stays marked and blocks the order until it is removed. The order is created in one step and then opened. The buttons that create the order and remove a volume are locked for a moment as on the page of a series |
| `/orders/{id}` | Date, order number, state, total price and progress of the delivery with the same counts as in the list, and a link to the order in the shop. Edits shop, date, link and order number. Shows every item with its volume, price, expected delivery date and state (ordered, pre-ordered, delivered or cancelled), edits price and expected delivery date of any item, and cancels an open item after a confirmation. Adds volumes of any series to the order, also to a completed one, with the search, the volume grid and the defaults of `/orders/new`; volumes with an open item in this order are not offered. Every volume is added on its own, so a message says if some of them could not be added. Deletes the order with all its items after a confirmation and then opens the list of the orders. Buttons that send a change are locked for a moment as on the page of a series |
| `/scan` | Toggle Receive / Check, starting with Receive, camera, result of the last scan. Receive also shows the list of the volumes received by scanning, starting with the newest, with a button per entry that undoes the receipt. An entry has no button if its change is not answered yet, which a text says if it is waiting to be sent, if it was rejected, if the volume is no longer received, or if its current receipt may be the one of somebody else; the entry links to the page of the volume, where the status can be changed. Mode and list are kept until the app is reloaded or closed. The buttons of the list are locked for a moment after every scan and every answer, because they can move. Switching the mode keeps the camera running and removes the result. A book that is still in front of the camera is not scanned again, so a hint says to take it away briefly. If a receipt was rejected, Check says so and refers to Receive; a rejected scan, assignment, dismissal or resolution is reported there by the notice. For an unknown ISBN, Receive shows the looked-up cover, title, publisher and release date, and a form with the proposed edition and volume, whose button says whether it assigns, creates or receives. If an existing volume also gets the cover or the release date, the form says so above the button. If the assignment is rejected, the reason appears below the form and is scrolled into view. The scan can be dismissed or postponed there. Below the receipts, Receive lists the other unresolved scans with their date and a hint if the scan is not sent yet or its last change was rejected, starting with the newest; they can be assigned and dismissed, and a rejected scan can be sent again. An assignment that is not answered yet is sent again automatically, and the volume is received after the answer. Until then, scanning the book again changes nothing. If a volume has the ISBN by now, it is shown instead of the form and can be received. Check shows no unresolved scans, because it changes nothing |
| `/suggestions` | Accept or dismiss new volume suggestions |
| `/settings` | Language, AniList linking, push notifications, force sync, about. AniList linking: links an account, or shows the linked one with avatar, name and expiry date, or a notice if the link has expired. The account can be linked again at any time and unlinked after a confirmation, which says that the reading progress is removed as well. After the return from AniList a message shows the outcome. Without an API client a hint refers to `/settings/system` instead of offering the link. As long as an account is linked and the link has not expired, a button synchronizes the reading progress, also without an API client. While the synchronization runs, the whole section is locked and a text says that it can take up to 90 seconds. Afterwards a message shows the outcome: success, no usable link (the section then shows its current state), last synchronization less than a minute ago or rate limit of AniList (both with the waiting time), or another failure. Buttons that send a request are locked for a moment as on the page of a series |
| `/settings/system` | AniList API client with the redirect URL to register, Google Books API key with a hint that Google Books only returns results with one and that the metadata lookup works without it through the other sources, time zone |
| `/setup` | First-run setup wizard (setup mode only) |

## 11. Cross-Cutting Concerns

- **Localization:** `.resx` resources in `Tsundoku.Shared` (`Localization/SharedResources`) for `en` and `de`, a unit test fails when a key is missing in one language. The initial culture is taken from the browser (`Accept-Language` on the first sign-in) and stored per user in `AppUser.Culture`. Server and client both pick the most preferred supported language from the browser's language list (`Accept-Language` on the server, `navigator.languages` in the client), falling back to English. The client caches the culture in the browser storage, because WebAssembly applies it on startup; changing the language on `/settings` stores it on the server and reloads the app. Dates and currency (always EUR) are formatted per culture. Every new text must be added in **both** languages. The only exception are the English and German texts of the error banner in `wwwroot/js/app.js`, which must be shown before Blazor and the localized resources are loaded.
- **Security:**
  - Cookie: `HttpOnly`, `Secure`, `SameSite=Strict`, persistent with a 14-day sliding expiration, so the session survives closing the browser or the installed PWA. It only keeps the ID token, which is needed to end the Keycloak session on sign-out; access and refresh tokens are dropped.
  - Sign-in and sign-out: `GET /account/login?returnUrl=…` (local return URLs only) and `POST /account/logout`, which also ends the Keycloak session. Sign-out is rejected with `400` if the browser reports another initiator (`Sec-Fetch-Site` other than `same-origin`, or an `Origin` that differs from the app), because `SameSite=Strict` does not protect against other hosts of the same site such as Keycloak.
  - Every `/api` endpoint requires an authenticated user unless it explicitly allows anonymous access. Only the setup API and `GET /api/anilist/callback` do: the browser returns from AniList with a navigation started by another site, so it does not send the `Strict` cookie of the sign-in. Unauthenticated requests get `401` from the cookie handler without contacting Keycloak; only `/account/login` starts the OIDC flow. Unknown API paths get `404` regardless of authentication.
  - Anti-CSRF: mandatory `X-CSRF: 1` header on all `/api` requests; requests without it are rejected with `400`. There are two exceptions. The first are `GET` requests for covers, because an `<img>` element cannot send the header. `SameSite=Strict` keeps other sites out, but not other hosts of the same site such as Keycloak. These are covered because the requests change no data of the collection, at most the cache of the metadata lookup, and the images carry `Cross-Origin-Resource-Policy: same-origin`, so another host cannot embed them. The second is `GET /api/anilist/callback`, because a navigation cannot send the header either. It is protected by the random `state`, which has to match the encrypted `SameSite=Lax` cookie of the browser that started the link and is valid for 15 minutes (see [8.1](#81-anilist-graphql-read-only)). The cookie of the sign-in stays `Strict`.
  - The first sign-in creates the `AppUser` (Keycloak `sub`, display name, culture from the browser); later sign-ins update the display name. If two first sign-ins of the same user race, the loser of the unique `sub` index uses the user created by the other.
  - Content Security Policy (including `wasm-unsafe-eval`; `style-src 'self'` without `'unsafe-inline'`, so the UI uses CSS classes instead of inline style attributes), `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy` on every response, including error responses.
  - Secrets encrypted in the database, never logged.
  - Rate limiting on sync and scan endpoints.
  - CodeQL and Dependabot enabled.
- **Logging:** structured JSON logs to stdout. No secrets or tokens in logs; the only exception is the one-time setup token, which is written to the log on purpose.
- **Health:** `/health` (liveness and database connectivity; the database check times out after 5 seconds).
- **Code conventions:** nullable reference types enabled, warnings as errors, central package management, `Reihitsu.Analyzer`, formatting with `reihitsu-format`, English only.

## 12. Repository, CI/CD and Development Workflow

### 12.1 Repository layout

```
.github/
  workflows/ci.yml          PR + called by release.yml: setup .NET 11, tool restore, reihitsu-format
                            check, build with warnings as errors, unit + integration + script tests
  workflows/release.yml     push to main, tag v* or manual run; publishes only after ci.yml passed
                            main: image → ghcr.io/<owner>/tsundoku:latest + :sha-<short>
                            tag v*: image → :<semver>, :<major>.<minor>, :<major>
  workflows/codeql.yml      PR + push to main + weekly: C# and JavaScript/TypeScript
                            (a language is skipped while the repository has no files of it)
  dependabot.yml            nuget, github-actions, docker; weekly, minor/patch updates grouped
  pull_request_template.md  Summary, motivation, linked issues, review notes, follow-up work
.claude/settings.json       SessionStart hook → scripts/setup-cloud-env.sh
.claude/, .opencode/        Squad role wrappers (agents/) and the /squad command (commands/)
.config/dotnet-tools.json   reihitsu-format, dotnet-ef
docs/                       concept.md, architecture.md, keycloak.md, operations.md, anilist.md
scripts/setup-cloud-env.sh  Installs the .NET 11 SDK (dotnet-install.sh) and restores tools
scripts/tests/              Tests of the scripts (run in CI)
squad/                      Development process: lead playbook and role files (agent-neutral)
src/                        Tsundoku.Server, Tsundoku.Client, Tsundoku.Shared, Tsundoku.Data
tests/                      Tsundoku.Server.Tests, Tsundoku.Client.Tests
AGENTS.md                   Repository conventions for every agent and contributor
CLAUDE.md                   Imports AGENTS.md and adds Claude Code specific notes
Directory.Build.props       Reihitsu.Analyzer, nullable, warnings as errors
Directory.Packages.props    Central package management
Dockerfile                  Multi-stage, base images pinned by digest, chiseled runtime image,
                            non-root, port 8080
global.json                 .NET 11 SDK
Tsundoku.slnx
LICENSE, README.md, .editorconfig, .gitattributes, .gitignore
```

GitHub Actions are pinned to full commit SHAs with the version as a comment; Dependabot keeps the pins and the image digests up to date.

### 12.2 Development workflow

Development happens in agent sessions (Claude Code cloud sessions or OpenCode) and GitHub Actions.

- Issues are implemented by the squad (`squad/README.md`): `/squad <issue>` makes the session agent the lead, which delegates to a planner, a plan reviewer, an implementer and a reviewer, asks the maintainer only open domain, user-facing or scope questions and the follow-ups, and opens the pull request. The process is agent-neutral; `.claude/` and `.opencode/` hold the per-harness role wrappers and the command.

- `AGENTS.md` contains the conventions for every agent and contributor; `CLAUDE.md` imports it and adds only Claude Code specific notes (cloud environment, network allowlist). The conventions include:
  - English only.
  - Run `reihitsu-format` before committing; builds must be warning-free.
  - Use feature folders; client pages access data only through the client data layer.
  - Add tests for every feature.
  - Never commit secrets.
  - Always add localization resources for `en` **and** `de`.
- A `SessionStart` hook installs the .NET 11 SDK, because cloud sessions may not ship it.
- Docker is not expected to be available in cloud sessions. Integration tests are marked with `Category=Integration` and run in CI only. In sessions: `dotnet test --filter "Category!=Integration"`.
- Workflow: session works on a branch → pull request → CI must pass → merge to `main` → the release workflow runs CI again on `main` and publishes the image `latest` only if it passes.

## 13. Milestones

### M0 – Foundation
Repository scaffolding, cloud session environment, solution structure with Reihitsu, CI, Dockerfile and release workflow, Dependabot/CodeQL, database foundation, system settings store, first-run setup wizard, BFF authentication, reverse proxy support and security headers, PWA shell, localization infrastructure, operations documentation.

**Done when:** the published image starts with only a connection string, the setup wizard configures Keycloak, users can sign in, the PWA can be installed on a phone, and switching between English and German works.

### M1 – Collection
Series/Edition/Volume entities, AniList search client, cover storage, offline-ready client data layer, add series flow, collection overview, series detail with volume grid and bulk edit, volume detail, edition management.

**Done when:** a complete collection can be captured manually.

### M2 – Orders
Order/OrderItem entities with status coupling, order pages, create order flow across series, pre-order derivation.

**Done when:** an order with volumes from three series sets all of them to `Ordered`, and cancelling an item resets its volume correctly.

### M3 – Reading progress
System settings page, AniList OAuth linking per user, progress sync, read state resolution and per-user display.

**Done when:** two users with different AniList progress see different read states in the volume grid.

### M4 – Scan and metadata
Metadata providers, barcode scanner, Receive and Check modes, ISBN assignment and unresolved scans.

**Done when:** scanning a volume on a phone marks it as `Received` and its order item as delivered, and an unknown ISBN is correctly assigned via the DNB lookup.

### M5 – Offline
IndexedDB store, pull sync, command outbox, service worker caching, offline UX and session expiry handling.

**Done when:** five volumes scanned in airplane mode arrive correctly on the server after reconnecting, and another user's device sees the changes after its next sync.

### M6 – Notifications
Web Push infrastructure, release reminders, overdue delivery reminders, new volume detection with suggestions page, AniList token expiry reminder.

**Done when:** all four notification types arrive exactly once on a phone with the installed PWA.

### M7 – Hardening
Rate limiting and security review, backup/restore verification, documentation completion, release `v1.0.0`.

**Done when:** `v1.0.0` is released and a restore from backup has been verified.

## 14. Backlog

Planned after `v1.0.0`:

- Excel import of an existing collection spreadsheet
- Statistics (spending per month/year, volume counts, unread pile)
- Shelf view with covers
- Release calendar
- Lending tracking
- Notes and ratings per volume
- CSV export

## 15. Risks

| Risk | Mitigation |
|---|---|
| DNB records do not always contain a clean volume number for manga | New volumes are only suggestions and must be confirmed |
| Browser storage eviction (especially Safari) | Recommend PWA installation, `storage.persist()`, server remains the source of truth |
| .NET 11 SDK missing in cloud sessions | `SessionStart` hook with setup script; the session network allowlist must permit the .NET download hosts and NuGet |
| AniList rate limits | Throttling, batched queries, hourly instead of immediate sync |
| Cached service worker behind a proxy or CDN | Cache bypass rule, documented in `docs/operations.md` |
| Lock-out through a wrong Keycloak configuration | Documented SQL reset that re-enables setup mode |
