# Architecture

This is a short overview for contributors. The [concept](concept.md) is the single source of truth for scope, architecture, data model and domain rules; operating Tsundoku is described in [operations.md](operations.md) and [keycloak.md](keycloak.md).

## Building blocks

One container hosts everything (see [concept: Architecture](concept.md#3-architecture)):

| Project | Purpose |
|---|---|
| `src/Tsundoku.Server` | ASP.NET Core host: static hosting of the client, BFF authentication, minimal APIs below `/api`, background services |
| `src/Tsundoku.Client` | Blazor WebAssembly PWA: pages, layout, service worker, plain CSS |
| `src/Tsundoku.Shared` | DTOs, enums and the localized texts (`Localization/SharedResources*.resx`) used by client and server |
| `src/Tsundoku.Data` | EF Core entities, `DbContext`, migrations and the versioning interceptor |

Server and client are organized in feature folders (`Features/Setup`, `Features/Account`, ...); cross-cutting code lives in `Infrastructure`.

## Request pipeline

The server processes every request in this order (`src/Tsundoku.Server/Program.cs`):

1. **Forwarded headers** of the reverse proxy (scheme, host, client address).
2. **Security headers** on every response.
3. **Anti-CSRF:** `/api` requests without `X-CSRF: 1` are rejected, except `GET` requests for covers, which come from `<img>` elements, and the return from AniList (`GET /api/anilist/callback`), which is a navigation started by another site.
4. **Setup mode:** while the sign-in is not configured, pages redirect to `/setup` and other API requests (including paths with a file extension) answer `503`.
5. **Authentication** (cookie, OpenID Connect) and **authorization**. The cookie handler is the default challenge scheme, so endpoints that require a user answer `401` without contacting Keycloak.
6. Endpoints: static files of the client, `/health`, `/account/login`, `/account/logout`, the API group `/api` (authenticated by default; the setup API and the return from AniList need no sign-in, and unknown paths answer `404` anonymously) and the fallback to `index.html` for client routes.

## Configuration

Apart from the connection string, all settings are stored in the `system_settings` table and exposed through a configuration provider with the lowest priority (see [concept: Configuration](concept.md#5-configuration-and-first-run-setup)). Writing a setting reloads the configuration, so typed options (`OidcOptions`, `GeneralOptions`, ...) change without a restart. A change of the authority, client ID, client secret or `RequireHttpsMetadata` clears the cached options of the OpenID Connect handler; reloads that leave them unchanged keep the handler and its cached discovery document. The handler reaches Keycloak through an `IHttpClientFactory` client, so rebuilding its options does not create new connection pools.

The system settings page reads and saves its values through `GET` and `PUT /api/settings/system`. They are neither synchronized entities nor commands, so the page uses `SystemSettingsClient` instead of the store. On the server, `SystemSettingsEditor` reads the values in effect from the typed options and reports secrets only as existing or missing. `SystemSettingsChangeBuilder` validates the edited values and turns them into changes for `SystemSettingsService`, and `SystemSettingOverrides` finds the settings fixed by another configuration source.

The store takes the time zone only from the change feed. After saving, `SystemSettingsClient` therefore pulls if the returned time zone differs from the one in the store, so that the change applies at once in this app.

## Sign-in

1. The client loads the signed-in user from `GET /api/account/me`. A `401` sends the browser to `/account/login`, a `503` with `X-Setup-Required` opens the setup wizard. If the server cannot be reached, `AccountService` uses the user stored on the device by the last successful request, so the app also starts without a connection.
2. `/account/login` challenges the OpenID Connect handler explicitly and starts the authorization code flow with PKCE at Keycloak. The redirect URI is built from the public base URL stored by the setup wizard (`General:PublicBaseUrl`); without it, from the request.
3. Keycloak posts the code to `/signin-oidc`. The server redeems it, creates or updates the `AppUser` and issues the persistent HttpOnly authentication cookie, which keeps only the ID token.
4. `POST /account/logout` removes the cookie and ends the Keycloak session. It is only accepted from the app's own origin (`Sec-Fetch-Site` and `Origin` checks). In the client, `SignOutForm` first asks the user if changes are waiting to be sent, then removes the collection, these changes, the user and the culture from the device and posts the form. If the question cannot be shown, nothing is removed. A failure to remove them does not prevent the sign-out. If the browser restores the page with the back button afterwards, the page is loaded again, because its memory still contains the collection. While offline the form is disabled.

## AniList

`Features/AniList` contains the typed clients of AniList: `AniListClient` for the GraphQL API and `AniListOAuthClient` for the authorization server, which is only used to [link an account](#account-linking). Every request to the GraphQL API passes these handlers, from the outside in:

1. **Total timeout** of 90 seconds and **retry** with at most three retries. A `429` is retried after the delay AniList indicates; network errors, timeouts, `408` and `5xx` are retried with exponential backoff.
2. **Rate limit:** the request waits while AniList limits the rate.
3. **Attempt timeout** of 10 seconds. It is the innermost handler, so waiting for the rate limit does not count as a slow attempt.

AniList limits the server as a whole, so the state of the rate limit is a singleton shared by all requests. One `429` therefore pauses every request instead of letting each one collect its own.

A wait only starts when it and one further attempt fit into the 90 seconds. Otherwise the `429` is returned at once, so the caller learns how long the limit lasts; running into the total timeout would lose that delay. The endpoints for the search, for a single medium and for the manual progress sync report it as `503` with `Retry-After`.

The search response does not contain AniList's cover addresses. `AniListMediaMapper` turns them into paths of the endpoint `GET /api/anilist/covers/{size}/{fileName}`, and `AniListCoverReference` converts between the two. The endpoint loads the image through `CoverImageDownloader` (see [Covers](#covers)). These downloads go to another host than the GraphQL API and do not pass the handlers above.

A series created from a search result gets its cover in two steps:

1. The client generates an ID and appends it to the `CoverImageUrl` of the result: `PUT /api/anilist/covers/{size}/{fileName}/{id}`. The endpoint builds the address on AniList with `AniListCoverReference` and passes it to `CoverImageService.StoreFromUrlAsync`, which takes the image from the cache or downloads it again.
2. The client sends `CreateSeriesCommand` with this ID as `CoverImageId`.

An existing series only knows its media ID, from which the file name of the cover cannot be derived. The client therefore first requests the medium with `GET /api/anilist/media/{id}` and then follows the same two steps with `SetSeriesCoverCommand` (`AniListSearchClient.StoreCoverOfMediaAsync`).

### Account linking

`AniListLinkEndpoints` and `AniListLinkService` link a user with an AniList account (see [concept: AniList](concept.md#81-anilist-graphql-read-only)):

1. `POST /api/anilist/link` creates an `AniListPendingLink`, which `AniListLinkStateProtector` encrypts into the cookie `__Host-Tsundoku-AniList`, and returns the address at AniList. `AniListRedirectUrl` creates the redirect URL for this address and for the system settings page, because AniList only accepts the registered one.
2. `GET /api/anilist/callback` carries neither the sign-in nor the anti-CSRF header. It takes the user from the pending link and sets it as the user of the request, so that the change is recorded as made by this user.
3. `AniListLinkService.CompleteAsync` redeems the code with `AniListOAuthClient`, requests the account with `AniListClient.GetViewerAsync` and downloads the avatar. Only then does it access the database: in one transaction, which first takes the lock of the change sequence, it saves the account and deletes the reading progress of a previous other account.

`UnlinkAsync` deletes the reading progress in the same way. Both use `ExecuteWithChangeSequenceLockAsync`, which repeats the transaction after a deadlock with a writer that has locked the user first. In the client, `AniListLinkClient` pulls after a link was removed, because the pages would otherwise keep showing the deleted progress and avatar. A new link loads the whole app again.

`AniListOAuthClient` uses none of the handlers above: a code can be redeemed only once, so a request is never retried, and the rate limit belongs to the GraphQL API. The browser shows a blank page during the callback, and a reverse proxy may give up after 100 seconds. Token and account are therefore limited to 60 seconds together, after which the link fails, and the avatar to 10 seconds, after which the account is linked without it. Both limits use `TimeProvider`.

### Progress sync

`Features/Progress` stores the reading progress of the linked users (see [concept: AniList](concept.md#81-anilist-graphql-read-only)). `ReadingProgressBackgroundService` synchronizes all users at startup and every hour, each in a scope of its own, and `ReadingProgressEndpoints` offers the manual sync. Both use `ReadingProgressSyncService`:

1. It reads the user and decrypts the access token. Without a usable link it ends without a request.
2. `AniListClient.GetMediaListAsync` requests the complete list, before any transaction is started. Everything that is not on the list is deleted later, so a response that could be incomplete is a failure.
3. In a transaction that first takes the lock of the change sequence, it reads the user again and stops if the account was unlinked or replaced in the meantime. It then compares the list with the series and the stored progress and saves the difference.

Unchanged progress is not written, because every write gets a new change sequence and is sent to all clients again.

`ReadingProgressSyncGate` lets only one user be synchronized at a time, so an older list never overwrites a newer one. A manual sync waits for at most the user being processed. `ReadingProgressSyncThrottle` limits the manual sync to one per user and minute. It checks and records an attempt in one step and keeps the attempts in memory.

A rejected token is reported by `AniListException.IsTokenInvalid`. The link is then marked as expired by setting its expiry to the current time, unless the account was linked again in the meantime.

In the client, `ReadingProgressClient` starts the manual sync and pulls after a success. The pull belongs to this client and not to `AniListLinkSection`, because components have no access to `SyncService`, and because it then also runs if the user has left the page.

## Metadata

`Features/Metadata` looks up the metadata of an ISBN (see [concept: Metadata lookup by ISBN](concept.md#82-metadata-lookup-by-isbn)). `MetadataLookupService` reads the cache first and then asks `MetadataProviderChain`, which asks the implementations of `IMetadataProvider` in the order of their registration in `MetadataExtensions`. The first result determines all values except the cover. For the cover, the chain asks the remaining providers until one with large covers (`IMetadataProvider.HasLargeCovers`, only Open Library) has returned one, and only takes over their `CoverImageUrl`. A small cover is kept until a large one is found, and then as `FallbackCoverImageUrl`:

- **Failures:** a provider returns `null` if its source does not know the ISBN and throws if anything fails. Only the chain handles these exceptions: it logs a warning, continues with the next provider and sets `MetadataLookupResult.HasFailures`. A failure during the search for a cover only counts if no large cover was found, because otherwise another lookup could at most add a smaller cover as a fallback. The cancellation of the caller is not a failure and ends the lookup.
- **No retries:** the next provider is the answer to a failure, and somebody waits with a book in their hand. Every provider has a timeout of 10 seconds including the body, so a lookup takes at most 30 seconds. Results of the DNB and of Google Books can take that long as well, because the other providers are asked for the cover.
- **API key:** the key of Google Books is sent in the header `X-goog-api-key`, because an address ends up in logs and exceptions. A `429` without a key is no result: it is the permanent answer of Google, and as a failure it would turn every unknown ISBN into an error.
- **DNB:** `MarcField` is the only place that sees the raw texts of the DNB. It removes the marks around leading articles and composes the characters, which are sent decomposed. `DnbRecordMapper` reduces the records of an ISBN to one result.
- **Titles:** `VolumeTitleParser` splits a title into series and volume number for all providers. It is a heuristic that rather returns nothing than the number of a set. The exception is `Box` directly in front of a marked number: it counts as part of the series name, because `Blue Box, Vol. 1` is a volume of the series `Blue Box`. A real box with such a title is therefore read as a volume.

`GET /api/metadata/covers/{isbn}` serves the cover of a result and `PUT /api/metadata/covers/{isbn}/{id}` stores it. Both repeat the lookup, which usually reads the cache, and pass its `CoverImageUrl` to `CoverImageDownloader` or `CoverImageService.StoreFromUrlAsync` (see [Covers](#covers)). If this ends with a `CoverImageException`, they try `FallbackCoverImageUrl`, and only answer `502` if there is none or it fails as well. Both properties stay the addresses at the sources, because the response is also what the cache stores and what the server downloads from.

`MetadataCache` stores a result as one JSON text, because it is only read and written as a whole. Content that can no longer be read counts as not cached, so a change of `IsbnMetadataResponse` needs no migration. `FallbackCoverImageUrl` is therefore `required` although it can be `null`: entries stored without it count as not cached, and the next lookup finds the fallback. Every write also deletes the expired entries. Only results without a failure are cached. If a provider fails permanently, for example because the API key of Google Books is invalid or its quota is exhausted, a result without a cover of Open Library is therefore never cached, and every lookup of its ISBN asks all providers again. The result is still returned, and the warning of every failure points to the cause.

## Covers

`Features/Covers` stores the cover images of series and volumes and the avatars of the linked AniList accounts in the database and serves them (see [concept: Entities](concept.md#62-entities)).

- **Validation:** `CoverImageContent` can only be created from a valid image, so downloads and uploads follow the same rules. The stored media type is the one the signature of the file identifies.
- **Download:** `CoverImageDownloader` only requests `https` URLs and limits the size of an image and the time of a download including its redirects. It follows at most 3 redirects, and only to `archive.org` and its subdomains, where Open Library keeps its covers. `AllowAutoRedirect` stays off, because the handler would follow a redirect to any host, also to one only the server can reach. The URLs must come from the server's own providers, never from a client. `CoverImageService.AddFromUrlAsync` adds the image to the context and leaves saving to the caller, so an image and the entity using it can be saved together. `CoverImageService.StoreFromUrlAsync` saves the image itself under an ID generated by the client, with the same results as an upload. Call both before starting a transaction: saving a synchronized entity takes a lock until the commit, which a download must not prolong. `SyncCommandExecutor` already takes this lock before it calls a command handler (see [Client data layer](#client-data-layer)), so a handler must not download a cover.
- **Cache:** the downloader keeps images in `CoverImageCache`, a memory cache of 50 MB. Simultaneous requests for one URL share a download, which continues when one of the callers gives up. Failures are not kept.
- **Upload:** `PUT /api/covers/{id}` takes the image as request body and an ID generated by the client. It saves the image unassigned. It never changes an existing row, so repeating it is harmless. In the client, the page prepares the file with `CoverClient` and passes the image with `SetSeriesCoverCommand` or `SetVolumeCoverCommand` to the dispatcher (`CollectionPage.SubmitCoverAsync`). `SyncService` uploads it and then sends the command (see [Client data layer](#client-data-layer)). `CoverClient` reads the file into memory first, because the input element is gone once the user has left the page. An image above the limit is then scaled down by the JavaScript function `tsundoku.covers.scaleDown` in `app.js`. `IBrowserFile.RequestImageFileAsync` is not used: it never ends for a file that is no readable image, and it needs the input element until the end.
- **Serving:** `GET /api/covers/{id}` answers with immutable cache headers. Errors carry none, because a cached `404` would hide a cover.

## Client data layer

Pages read the collection only from the `CollectionStore` and change it only through the `CommandDispatcher` (both in `src/Tsundoku.Client/Features/Sync`). A page never gets collection data through an HTTP service of its own. A unit test keeps components from injecting `HttpClient`, `SyncClient`, `SyncService` or `LocalStore`. There are two exceptions: `MainLayout` uses `SyncService` to load the collection after the sign-in, first from the device, then from the server, and to send the changes that are still waiting, and `SignOutForm` uses `LocalStore` to remove the data from the device.

A page that aggregates the collection reads all entities of every type it needs once and groups them (`SeriesOverview` and `OrderOverview` are examples), because every list query of the store reads all entities of its type. `HasLoadFailed` tells pages that the collection could be loaded neither from the device nor from the server, so they do not show a loading indicator forever. With a stored collection, a failed pull leaves it `false`.

**Path of a command**

1. A page creates a command (`src/Tsundoku.Shared`, for example `SetVolumeStatusCommand`) with the version of the entity it shows and passes it to the dispatcher. A bulk change is a list of commands.
2. The store adds the command to its pending commands, which are the outbox in memory. Pages see the confirmed entities with the pending commands applied on top (`CommandProjection`), so the change is visible at once. The dispatcher adds the current time to a receipt that carries none.
3. `SyncService` stores the command on the device. Only then it can be sent. All writes of `LocalStore` run in the order of the calls, so the device never has a command without an earlier one.
4. `SyncService` sends all unanswered commands to `POST /api/sync/commands`. Requests run strictly one after another. Commands added while a request is running are part of the next one.
5. `SyncCommandExecutor` runs every command in its own transaction: it takes the lock of the change sequence, skips commands already recorded in `command_logs`, calls the handler of the feature (`Features/Series`, `Features/Volumes`, `Features/Orders`, `Features/Progress`, `Features/Scan`) and saves the change together with the record.
6. A rejected command is removed from the pending commands, which undoes its change. Every answer is followed by a pull, which replaces the other commands by their stored effect and removes them from the device in the transaction that saves it. If the app is closed in between, they are sent again and answered as duplicates.

`DispatchAsync` returns after the first attempt. Without an answer, `CommandSubmission.Results` is `null` and the commands stay pending. `CommandSubmission.Completion` ends with the results as soon as a later attempt is answered. Nobody has to repeat anything: `SyncService` does it with a `RetryTimer`, and at once when `ConnectivityService` reports a connection. It remembers on its own that a pull is due, because a request whose commands were all rejected leaves no pending command behind.

Only `400` is not simply repeated, because one command the server cannot read would block the outbox forever. `SyncService` then sends the commands one by one and gives a refused one up only after the server has answered an empty request.

**Refusals**

A refused command stays on the device as `OutboxRefusal`. The caller of `DispatchAsync` passes `showResults`, which is called with the results of the first attempt and returns whether the user sees them. If so, the refusal is removed. In every other case, which includes every later attempt, it appears in `CollectionStore.Refusals` and `OutboxNotice` shows it. `OutboxText` names the entry, also if it is deleted or was never created.

**Covers in the outbox**

An uploaded image belongs to the `PendingCommand` that assigns it and is stored in the same record.

- **Beside the order:** images are uploaded one at a time and independently of the requests. Until then the command is neither sent nor part of the projection, so the page shows the previous cover (`HasWaitingCover`) and other commands carry the right version. This is only possible because nothing depends on a cover command.
- **After the upload,** the command moves behind all pending ones, and the image is removed from memory and from the record. From then on it is an ordinary command that keeps its place on the device, so a later choice of a cover also wins after a restart.
- **Unwanted covers:** `CollectionStore.AddPending` drops a cover that is not uploaded yet if a later command sets the cover of the same entity or deletes it.
- **Who has a cover:** code that fills a missing cover, like the assignment of an ISBN, has to regard `HasWaitingCover` besides `CoverImageId`.

**Commands that depend on each other**

The server commits every command on its own, so a batch such as a series with its edition and volumes can be applied in part. `AddSeriesPage` shows how to deal with this:

- It checks all commands with `SyncCommandValidator` before it sends anything. The server applies the same rules, so none of them is rejected as `Invalid` after the first ones were stored. Only `SetVolumeReadOverride` has a rule the validator cannot check: `VolumeReadOverrideCommandHandler` rejects it as `Invalid` if it names another user than the signed-in one.
- It stores the cover before the command that refers to it. The server rejects a command with an unknown or deleted cover with `CoverNotFound`.
- A command that only makes sense after another one has to check its effect on the server. `ResolveUnresolvedScan` is rejected with `IsbnMismatch` if the volume does not have the ISBN of the scan, for example because the assignment before it in the same request was rejected.
- It never dispatches the same commands again: the outbox repeats unanswered ones, and rejected ones would be rejected again. A new attempt creates new commands.

`CollectionPage`, the base class of `SeriesDetailPage`, `VolumeDetailPage`, `OrderDetailPage` and `CreateOrderPage`, starts one change at a time. After the first attempt, a change without an answer counts as done (`SubmissionOutcome.Waiting`): the page closes the form or opens the next page as after a success. The components of a page only raise events, so the page can block every other change while one is being sent. With `ControlLock` (`Infrastructure/Controls`) it locks commands for a moment after the controls of the page were replaced, so that a double tap does not trigger a button that has just appeared under the finger. A new state that decides which controls are shown belongs into `GetControls` of the page. `AniListLinkSection`, which is not part of the collection, uses `ControlLock` in the same way.

Leaving a page or showing another entity suppresses the outcome of a change on the page, never the change itself, and `OutboxNotice` then reports a refusal. This also applies to commands that need a preparation: `SubmitCoverAsync` and `PrepareAndSubmitAsync` send them even if the user has left the page in the meantime. They do not regard the lock described above, so a page that starts `PrepareAndSubmitAsync` with a tap checks `IsLocked` itself.

**Orders and the status of volumes**

The page of a series passes the selected volumes to `CreateOrderPage` in the state of the history entry (`OrderSelection`): several hundred identifiers would make an address too long for the server, and a service would keep the selection after it has been used.

Orders and the status of their volumes depend on each other (see [7.1 of the concept](concept.md#71-volume-status)), so one command can change several entities. The coupling is implemented twice: on the server by `OrderCommandHandler` and by `OrderItemUpdater`, which the handlers of series, editions and volumes call when they receive or delete volumes, and on the client by `CommandProjection`. Both use the shared `OrderItemRules`. A change to one side needs the same change on the other one, including the versions of the changed entities: `OrderProjectionTests` and `OrderCommandApiTests` test the same rules, and `ClientSynchronizationTests` compares both results.

`SetVolumeStatus` with `Received` and `MarkVolumeReceived` have the same effect. `ReceivedAt` of the volume and `DeliveredAt` of the item get the same point in time, which identifies the item to reopen when the receipt is undone. Both commands carry the time of the action in `ReceivedAt`; the server limits it to its own time.

**Read states**

The read state of a volume is derived in the client by the shared `ReadStateResolver` (see [7.2 of the concept](concept.md#72-read-state-per-user)) and never stored. A page creates one `VolumeReadStates` per rendering, which reads users, progress and overrides once from the store and then returns the states of any volume of the series.

`SetVolumeReadOverrideCommand` refers to the override with its `EntityId` and `BaseVersion`, but `VolumeReadOverrideCommandHandler` and `CommandProjection` look for an existing one by user and volume. If two devices of a user each create an override, the later command changes the first one and is a conflict. The handlers of series, editions and volumes delete the overrides of deleted volumes with `VolumeReadOverrideUpdater`.

**Path of a pull**

Before its first request, `SyncService` loads the collection and the outbox stored on the device and passes both to the store in one step (see *Local store* below), so that no page sees the collection without the waiting changes. `SyncService.PullAsync` then sends the waiting commands and, whether they are answered or not, requests `GET /api/sync/changes?since={cursor}&database={databaseId}`. `ChangeFeedService` reads all series, editions, volumes, orders, order items, reading progress, read overrides, unresolved scans and users changed since the cursor, including deleted ones, from one snapshot. If the cursor does not belong to the current history of the database (see [9 of the concept](concept.md#9-offline-support)), it returns the whole collection as for a request without a cursor. Such a response is marked with `IsComplete`. The response also contains the configured time zone, the only setting in the feed. The store takes the entities over as confirmed ones, replacing the previous ones if the response is complete, keeps the new cursor, the database and the time zone and raises `Changed`, so pages render again. Cover images are not part of the feed: a series or volume only carries its `CoverImageId` and a user the `AvatarImageId`, and an `<img>` element loads the image from `GET /api/covers/{id}` (see [Covers](#covers)).

`CollectionCalendar` derives the current date from the clock and this time zone. Everything that depends on the current date of the collection, such as whether a volume is pre-ordered, uses it instead of the time zone of the browser, so that all users see the same.

A new command type needs an entry on `SyncCommand`, a rule in `SyncCommandValidator`, a handler method called by `SyncCommandExecutor` and a case in `CommandProjection`; tests fail if one of them is missing.

**Local store**

`LocalStore` keeps the collection, the outbox and the signed-in user in IndexedDB through the module `wwwroot/js/local-store.js`. `SyncService` saves the changes of every pull after the store has taken them over. Errors are ignored: without storage the app works from memory. Only for commands `LocalStore` returns whether they are stored, so that `OutboxNotice` can warn.

- **Structure:** one object store per list of `SyncChangesResponse` and the store `metadata` with the cursor, the database, the time zone, the format and the user. The entities and their cursor are written in one transaction. A new list in the feed needs an object store and a higher database version in the module; a unit test fails if the object store is missing. The object store `outbox` contains one record per command (`StoredCommand`). Its key is a growing number, because commands created in the same millisecond cannot be ordered by their identifiers.
- **Stored commands are a contract between versions of the app:** a later version has to read and send the commands an earlier one has stored. A new property of a command must therefore be optional, and a property, a command type or an `OutboxRefusalReason` must not be renamed. A unit test reads the fixed JSON of every command type. A command that cannot be read is reported and does not affect the others, because every command is stored as a text of its own.
- **Several tabs** share the database, but each has its own cursor. A complete response always replaces the stored collection. Changes are only written if they continue it: same database, same format, and the stored cursor lies between the cursor of the request and the one of the response. Otherwise a tab could move the stored cursor past changes it has never written. Skipped changes are pulled again with the next start.
- **Format:** the stored collection carries the identifier of the build of `Tsundoku.Shared`. If it was saved by another version of the app, it is shown, but the next pull loads the whole collection again, because the stored entities can lack new values.
- **Limit of the format:** the new version can only show the stored collection if it can still read it. With a new `required` property it cannot. The data then counts as not stored and is loaded again with the next connection. The same applies to the stored user, but not to the outbox.
- **Signing out:** `ClearAsync` waits for a running save and prevents later ones, so that a pull that is still running does not write the collection back.

## Barcode scanner

The component `BarcodeScanner` (`src/Tsundoku.Client/Features/Scan`) reads ISBNs with the camera. A page embeds it and handles its only event, which passes the 13 digits:

```razor
<BarcodeScanner OnIsbnScanned="HandleIsbnAsync" />
```

- **Module:** `wwwroot/js/barcode-scanner.js` controls the camera and decodes its image. It knows neither ISBNs nor texts: it reports the texts of all EAN-13 codes in the visible part of the camera image, and the result of a start as the name of a `BarcodeScannerState`. The component imports it when it is shown, so the decoder is not part of the start of the app. The area on the page cuts off the edges of the camera image; the module does not decode them, so a book the user cannot see is never scanned.
- **Component:** checks the texts with `Isbn13`, suppresses repeated reads and shows the states. It raises an ISBN again only after it has not been read for 2 seconds or after the camera was started again.
- **Camera:** it starts with a tap, never by itself. It stops when the component is removed and when the app goes to the background.
- **Decoder:** `wwwroot/lib/zxing-wasm` contains the unmodified files of the npm package `zxing-wasm`. Version, source, integrity and licenses are in its `NOTICE.txt`. By default the library loads its WebAssembly from a CDN, which the Content Security Policy blocks, so the module always overrides the address.

**Updating the decoder:** Dependabot does not cover the vendored files.

1. Download the package from the npm registry and compare it with the `dist.integrity` value the registry states for the version.
2. Replace all files listed in `NOTICE.txt` together; the scripts and the WebAssembly of different versions do not fit. Take over the license of `zxing-cpp` from its repository if it has changed.
3. Update `NOTICE.txt`. The commit of `zxing-cpp` is in `es/share.js`. A unit test fails if the files and the notice belong to different versions.
4. Scan a book in the browser, because no automated test runs the decoder.

### Scan modes

`ScanPage` embeds the scanner and passes every ISBN to `ScanSession`, which holds the mode, the last result and the receipts made by scanning. The mode Check only reads the store.

- **Why a service and not `CollectionPage`:** `CollectionPage` sends one change at a time and ignores others until it is answered, so it would drop the second book of a pile. `ScanSession` dispatches every receipt at once, and `SyncService` keeps the order of the requests. As a service it also outlives the page: the list is still there when the user comes back, and no answer is lost.
- **Waiting changes:** an unanswered receipt or undo is kept by the outbox. `ScanSession` awaits `Completion` and then applies the rules below, however late the answer is. The store shows the waiting changes in their order, so its status is the one the next command meets: a book whose receipt is waiting is "Already received", and a book whose undo is waiting gets a new receipt. After a restart the outbox still sends the changes, but the list is empty.
- **Undo:** `VolumeCommands.UndoReceipt` restores the previous status. Only the change from `Received` to `Ordered` reopens the order item, so for any other previous status it sends two commands, the first of which sets `Ordered`.
- **When an undo is offered:** the current receipt of the volume has to be the one made by scanning.
  - *At the answer:* the store can be outdated at the scan, so somebody else may already have received the volume. `ScanReceipt.IsOwn` is therefore only set if the server answers `Applied`, which means that the scan was based on the current version, and if the store then shows the version that results from the receipt. `Conflict` is no proof, and neither is `Duplicate`, because it hides whether the lost first answer was a conflict.
  - *Afterwards:* the volume can be set back and received again elsewhere. `ReceivedAt` tells the receipts apart. `ScanSession` takes it over while the store shows the version of the own receipt, because the store contains the time of the client until a pull succeeds. If the store has never shown this version, or another receipt follows, the undo is not offered.
  - *Waiting undo:* it is sent like every other waiting change, also if the store shows that somebody else has received the volume again. The last write wins, and the server logs the conflict.
- **Feedback:** `ScanFeedback` wraps `wwwroot/js/scan-feedback.js`, which generates the tones with Web Audio and needs no audio files. Browsers only allow sound after a tap. The module therefore has to listen before the tap that starts the camera, so the page shows the scanner only after the module has started or failed to load. Each name of `ReceiveOutcome` is the name of a signal. Errors never reach the page. An assignment gives no signal, because the user is looking at the screen.
- **Unknown ISBN:** Check only shows a notice. Receive passes the ISBN to `UnresolvedScanTracker`.

### Unresolved scans

Three services handle the ISBNs no volume has. Like `ScanSession` they outlive the page, so an assignment finishes if the user leaves the page or scans the next book.

- **`UnresolvedScanTracker`** records scans and owns what the store does not show about such an ISBN: an assignment that is not answered yet, and the reason of a rejected scan, dismissal, resolution or assignment. It knows neither of the other two. A scan that is not sent yet is part of the store and the outbox. The tracker also knows whether the scan page is open and in which mode, which decides whether the page or the notice reports a rejection: the mode Check does not show the unresolved scans.
- **`UnresolvedScanOverview`** merges the store and the tracker into one entry per ISBN with a state. An assignment decides about the state, because it covers all scans of the ISBN. The result, the list and the dashboard read only the overview and show its state with `UnresolvedScanStatus`, so they never contradict each other.
- **`VolumeAssigner`** assigns first and receives after the answer, so a rejected assignment never receives a volume:
  1. It stores the cover if the volume is new or has none. A failure does not stop the assignment. This comes before the assignment, so the scan is still open if the app is closed while a slow cover is loading. The command of an existing volume is then created from the current values of the store, because the volume can have changed in the meantime, but with the version the user has seen.
  2. It sends the command of the volume and waits for the answer, also if it only comes with a later attempt. For a new volume, the request also contains `SetVolumeCover`. An existing volume gets its cover with a request of its own after the ISBN, and only if it still has neither a cover nor one that waits for its upload: the server executes every command of a request, also after a rejected one, so the volume could otherwise get the cover of an ISBN it did not get.
  3. `ScanSession.ReceiveAssigned` then receives the volume like a scan, unless it is already received, with the time at which the user confirmed the assignment, and afterwards resolves the scans. The receipt is stored before the resolution, so at any time either the receipt is stored or the scan is open.
- **Closing the app during an assignment:** the outbox sends the assignment after the restart, but nobody waits for its answer. The scan stays open, and its entry offers to receive the volume that has the ISBN by then. An existing volume does not get the looked-up cover in this case.
- **While an assignment is not answered,** it has precedence over the store, which already shows the volume with the ISBN: only the answer tells whether the book still has to be received. A scan of the same ISBN changes nothing until then.
- **Known ISBN:** `ScanSession.Receive` resolves open scans of the ISBN in a request of its own, because the commands of a receipt prove that it is an own one.
- **Proposal:** `VolumeProposals` contains the rules of [8.4 of the concept](concept.md#84-barcode-scanner) without any state. `IsbnAssignment` shows the proposal for one ISBN. It observes the store and the tracker itself: Blazor does not render it together with the page as long as its parameters are the same. It tells the page when its height may have changed, because this moves the buttons of the lists below it. It also shows the reason of a rejected assignment itself and moves the focus there: the form is hidden while the assignment is running, so the browser may have scrolled the result above it out of sight. The search for a series is not part of the form, because Enter in it would confirm the preselected volume.

## Styling and Content Security Policy

The Content Security Policy allows styles only from the app's own files (`style-src 'self'`, no `'unsafe-inline'`). Inline `style` attributes are blocked by the browser, so components must not rely on them: use CSS classes in the stylesheets instead. Keep this in mind for Blazor components that set inline styles themselves (for example `Virtualize` spacer elements) and check them in the browser before using them.

## Client

- The layout (`Layout/MainLayout`) shows a bottom navigation on phones and a navigation drawer on desktop; the theme follows the light or dark system setting.
- `MainLayout` shows the number of waiting changes in the app bar (`OutboxStatus`) and the notices in one fixed container, so that they do not cover each other: `OutboxNotice` and `UpdateNotice`.
- Pages are protected by default (`Features/_Imports.razor`); only the setup wizard allows anonymous access.
- The culture is applied on startup from the browser storage or the browser language and synchronized with the culture stored for the user.
- `ConnectivityService` knows whether the browser is online and raises `Changed`. Pages with online-only features show a notice and disable their controls while it is offline. It does not tell whether the server can be reached.
- The service worker precaches the app shell in published builds. `wwwroot/js/app.js` registers it and reports new versions to the update notice.
