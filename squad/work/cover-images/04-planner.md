Role: planner
Commit: bced52cfb881b17b2c8ed62db4266a90f2a8261d
Verdict: plan ready

This plan replaces `02-planner.md`. It includes the maintainer answers recorded in `00-lead.md` and addresses findings 1 to 5 of `03-plan-reviewer.md`. Implement #17 first, then #72.

## #17

### Goal

Covers of series and volumes are stored in Tsundoku's own database and served by Tsundoku itself, so they are part of every backup and no third party is contacted when the collection is displayed. A user can also supply an own image as cover; the client chooses its ID, so the upload can be prepared offline and repeated without harm. Images of the wrong kind or size are never stored. No page changes in this run; the pages that show or upload covers are #19 to #22.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Covers are served from the database | `CoverImageService`, `GET /api/covers/{id}` | `CoverApiTests` (integration): `DownloadedCoverIsServed`, `UploadedCoverIsServed` |
| Invalid content types and oversized images are rejected | `CoverImageContent.Create` used by download and upload; `MaxResponseContentBufferSize` for downloads; bounded read for uploads | `CoverImageContentTests`, `CoverImageDownloaderTests`, `CoverEndpointsTests` |
| Code, comments and documentation are in English | All files | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | Format, build and test runs | `reihitsu-format --check`, Release build, test run; integration tests in CI |

### Approach

New folder `src/Tsundoku.Server/Features/Covers`, registered by `AddTsundokuCovers()` in `Program.cs` and mapped by `api.MapCoverEndpoints()` in `ApiExtensions.MapTsundokuApi`.

| Type | Purpose |
|---|---|
| `CoverImageContent` | Validated image: `ContentType`, `Data`. Only created by `static Create(string? contentType, byte[] data)`, which throws `CoverImageException` |
| `CoverImageException`, `CoverImageError` | `DownloadFailed`, `InvalidContentType`, `TooLarge` |
| `CoverImageDownloader` | Typed `HttpClient`: `Task<CoverImageContent> DownloadAsync(Uri url, CancellationToken)` |
| `CoverImageService` | Scoped, uses `TsundokuDbContext` and the downloader: `Task<CoverImage> AddFromUrlAsync(Uri url, CancellationToken)`, `Task<CoverUploadResult> UploadAsync(Guid id, CoverImageContent content, CancellationToken)`, `Task<CoverImage?> FindAsync(Guid id, CancellationToken)` |
| `CoverUploadResult` | `Stored`, `AlreadyStored`, `Conflict` |
| `CoverEndpoints` | `GET /api/covers/{id:guid}`, `PUT /api/covers/{id:guid}` |
| `CoverExtensions` | `AddTsundokuCovers`, constants for size limit and timeout |

`Tsundoku.Shared` is not changed: the upload has no response body. The solution has no `InternalsVisibleTo`, so types that a test uses directly are public.

**Validation.** The declared media type (parameters ignored, case-insensitive) must be `image/jpeg`, `image/png` or `image/webp`, and the data must start with the signature of one of the three. The stored `ContentType` is the one the signature identifies, never the declared one. Reason: the header of an upload is chosen by the client, and the stored type is sent back from the app's own origin. SVG is therefore excluded, because it can contain script. Limit: 5 MB (5 * 1024 * 1024 bytes); exactly the limit is accepted. The maintainer approved types and limit.

**Download.** Same setup as `OidcDiscoveryValidator` in `SetupExtensions`: `AllowAutoRedirect = false`, `MaxResponseContentBufferSize` = limit, `Timeout` 30 seconds (covers the body, because the response is buffered). Only absolute `https` URLs are accepted, anything else is an `ArgumentException`. Error mapping: `HttpRequestException` with `HttpRequestError.ConfigurationLimitExceeded` becomes `TooLarge` (checked on SDK 11.0.101 with and without a declared length), other `HttpRequestException`, a timeout and a non-success status become `DownloadFailed`; cancellation by the caller passes through. Failures are logged as warnings. No retry. The documentation comment states that URLs must come from the server's own providers, never from a client.

**Saving a downloaded cover.** `AddFromUrlAsync` adds the entity to the context and leaves `SaveChangesAsync` to the caller. Reason: a command that creates a series has to save series and cover together, and the trigger of a synchronized table holds a global lock until commit, so no download may run inside a transaction. `Id` is generated when the entity is added, so the caller can set `CoverImageId` immediately. `Source` is the download URL.

**Serving.** `FindAsync` reads without tracking; the soft-delete filter turns a tombstone into 404. A success carries `Cache-Control: private, max-age=31536000, immutable`, `ETag: "<id>"` and `Cross-Origin-Resource-Policy: same-origin`. A matching `If-None-Match` is answered with 304, which `Results.Bytes(..., entityTag:)` does itself. Errors, including 404, carry neither `Cache-Control` nor `ETag`; a cached 404 would hide a cover. `private`, because the endpoint requires a signed-in user and a shared proxy cache would bypass that. The ID is sufficient as ETag because `Data` never changes: a new cover is always a new `CoverImage` with a new ID, and an upload never writes to an existing row. State this in the documentation comment of the entity `CoverImage`.

**Upload.** `PUT /api/covers/{id}`: the client generates the ID (UUID v7), as section 6.1 of the concept allows. The command that assigns the cover can therefore be created at once, also offline, and a repeated upload is harmless. The request body is the image itself, `Content-Type` its media type.

The endpoint checks in this order: the ID must be a UUID v7 (`id.Version == 7`), otherwise 400. This also refuses `Guid.Empty`, which `UuidV7ValueGenerator` would silently replace. A `Content-Length` over the limit is rejected; the body is read only up to limit + 1 bytes, because the length can be missing. Then the content is validated and handed to `UploadAsync`.

| Case | Answer | Effect |
|---|---|---|
| ID unknown | 201 with `Location: /api/covers/<id>`, no body | Row stored, `Source` is `null` |
| ID exists, same data | 204 | None; the row, its `Version` and `ChangeSequence` stay unchanged |
| ID exists, different data | 409 | None; the stored data is never replaced |
| ID belongs to a tombstone, whatever the data | 409 | None; the deletion is not undone |
| ID is not a UUID v7 | 400 | None |
| Over the limit | 413 | None |
| Type not allowed, or empty body | 415 | None |

- `UploadAsync` looks the ID up with `IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter])` and without tracking; otherwise a tombstone looks like an unknown ID and the insert fails with 500. "Same data" compares the bytes; the content type follows from them.
- Two simultaneous uploads with the same ID: the second insert violates the primary key. Catch the `DbUpdateException` with `PostgresErrorCodes.UniqueViolation` on the primary key of `CoverImage` (name read from the model), detach the entity, look the ID up again and answer by the table. Same pattern as `UserProvisioningService.ProvisionAsync`.
- `UploadAsync` saves itself, unlike `AddFromUrlAsync`: the upload is complete on its own and stores the image unassigned. Assigning it to a series or volume is a command of #18 and #22, which refers to the ID.
- A tombstone gets the same 409 as different data, because the client's reaction is the same: the ID is used up, do not repeat. An upload repeated after a lost response does not meet a tombstone in practice: the command that assigns the cover is only sent after the upload succeeded, and a cover nothing refers to is not replaced or deleted. A later cleanup of unreferenced covers (see "Follow-up candidates") has to keep this in mind.
- An endpoint instead of a command: the issue asks for the upload before the command API exists, and image data does not belong into a JSON command. Raw body instead of `multipart/form-data`: there is no other field, and form binding would require the antiforgery middleware the app does not use.

**Anti-CSRF header.** `AntiCsrfMiddleware` rejects every `/api` request without `X-CSRF: 1`, and an `<img>` element cannot send a header, so covers would be answered with 400. Add `ApiPaths.IsCoverImageRequest(HttpRequest)`: true for `GET` below `/api/covers/`; #72 adds `/api/anilist/covers/`. The middleware lets these requests pass; the maintainer approved this exception for `GET` requests for covers only. It runs before routing, so a path check is used instead of endpoint metadata. `PUT /api/covers/{id}` still needs the header. Extend the documentation comment of the middleware by the exception and its reason (see section 11 under "Concept and documentation").

### Data and migrations

_None._ `CoverImage`, its table and its trigger exist (`20261222180647_AddCollectionEntities`); the column lengths (100 and 2048) are sufficient.

### Localization and configuration

_None._ The endpoints answer with status codes only; texts come with the pages (#22). Limit and types are constants, not settings.

### Concept and documentation

- `docs/concept.md` 6.2, paragraph about cover images: `GET /api/covers/{id}` and its cache headers; a stored image never changes; allowed types and limit; `PUT /api/covers/{id}` with a client-generated ID, its answers for an existing ID (204, 409), and that a command assigns the image.
- `docs/concept.md` 9, "Push": image data is not part of a command. The outbox sends an uploaded cover with `PUT /api/covers/{id}` before the command that refers to its ID; the ID makes the upload idempotent. This adds the transport of image data; cover upload stays available offline and is not added to "Online-only features".
- `docs/concept.md` 11, "Anti-CSRF": the exception for `GET` requests for covers and why it is safe. `SameSite=Strict` keeps other sites out, but not other hosts of the same site such as Keycloak. That case is covered because these requests change no stored data and the images carry `Cross-Origin-Resource-Policy: same-origin`, so another host cannot embed them.
- `docs/concept.md` 6.1: unchanged, the plan follows it.
- `docs/architecture.md`: step 3 of the request pipeline names the exception; new section "Covers" (validation, download, upload with a client-generated ID, serving).
- `docs/operations.md`, "Reverse proxy": replace "a few megabytes (cover images are uploaded later)" with at least 5 MB for cover images.

### Tests

Project `tests/Tsundoku.Server.Tests`. New helper `Features/Covers/FakeCoverServer`: a stubbed primary `HttpMessageHandler` that records requests, answers per URL and can hold a response back, with `ConfigureClient(IServiceCollection)` like `FakeAniListServer`. WireMock is not used here, because the downloader only accepts `https`.

| Class | Asserts |
|---|---|
| `Features/Covers/CoverImageContentTests` | JPEG, PNG and WebP are accepted; the type of the signature wins over a different allowed declared type; `text/html`, `image/svg+xml`, `image/gif`, a missing type, HTML declared as `image/png` and empty data are `InvalidContentType`; limit accepted, limit + 1 `TooLarge` |
| `Features/Covers/CoverImageDownloaderTests` | Returns the image; oversized with and without `Content-Length` is `TooLarge`; wrong type is `InvalidContentType`; 404, a redirect, a connection failure and a timeout are `DownloadFailed`; cancellation passes through; an `http` or relative URL is refused without a request |
| `Features/Covers/CoverEndpointsTests` (test server without database, modelled on `AniListEndpointsTests`) | Upload over the limit is 413 with and without `Content-Length`; wrong type and empty body are 415; `Guid.Empty` and a UUID v4 are 400. The rejections happen before the database is used, so a context with an unused connection string is sufficient |
| `Features/Covers/CoverApiTests` (`Category=Integration`), serving | `DownloadedCoverIsServed`: bytes, type, `Source`, `Cache-Control`, `ETag`, `Cross-Origin-Resource-Policy: same-origin`, no `X-CSRF` sent. `If-None-Match` gives 304. Unknown and tombstoned ID give 404 without `Cache-Control` and `ETag`. Anonymous `GET` and `PUT` give 401 |
| `CoverApiTests`, upload | `UploadedCoverIsServed`: 201, `Location`, served under the ID the client chose, `Source` is null. `RepeatedUploadIsHarmless`: second `PUT` with the same data is 204, one row, `Version` and `ChangeSequence` unchanged. `UploadNeverReplacesStoredData`: different data under an existing ID is 409, `GET` still returns the first image. `UploadDoesNotRestoreDeletedCover`: same and different data under a tombstoned ID are 409, the row stays deleted with its data. `SimultaneousUploadsStoreOneImage`: a competing upload stored by `BeforeFirstSaveInterceptor` (exists in `Features/Account` of the test project) right before the save gives `AlreadyStored` for the same and `Conflict` for different data. A rejected upload stores no row. `PUT` without `X-CSRF` gives 400 |
| `Infrastructure/Api/ApiPathsTests` | `IsCoverImageRequest` is true for `GET /api/covers/<id>`; false for `PUT /api/covers/<id>`, `GET /api/covers`, `/api/coversx/1`, `/api/account/me` |

`AuthenticationTests.ApiRequestWithoutCsrfHeaderIsRejected` stays unchanged and proves that other paths still need the header.

### Out of scope

- Assigning a cover to a series or volume and tombstoning a replaced cover: commands, #18.
- Every page and the client side of the upload: #19 to #22.
- Resizing or re-encoding images: not requested, would need a new dependency.
- Covers in the change feed or in IndexedDB: #18 and #38.

### Open questions

_None._

### Notes

- The issue names no endpoint for the upload; `PUT /api/covers/{id}` is this plan's decision, see "Upload".
- The outbox and the commands do not exist yet (#18, #39). This run delivers the server side they need for offline uploads.
- Checked on SDK 11.0.101 in a scratch program: `Guid.Empty` has version 0, a random GUID 4, `Guid.CreateVersion7()` 7; `Results.Created(uri, null)` sends `Location` and an empty body.
- `AddFromUrlAsync` has no caller in production until #18 and #19 create series. The integration test calls it directly.
- An upload whose assigning command never arrives leaves an unreferenced row.
- #33 may need redirects for Open Library covers; the downloader refuses them.

### Revision

- Finding 1 (blocking, client-generated ID): `POST /api/covers` is replaced by `PUT /api/covers/{id}`; the client supplies the ID as section 6.1 of the concept describes. The answers for an existing ID (same data 204, different data 409, tombstone 409) and for simultaneous uploads are defined; stored data is never replaced. `CoverImageResponse` is dropped. See "Upload" and "Serving" under Approach, sections 6.2 and 9 under Concept and documentation, and the upload tests in `CoverApiTests` and `CoverEndpointsTests`.
- Finding 2 (reason for the exemption): section 11 of the concept also names what covers other hosts of the same site: no change of stored data, and `Cross-Origin-Resource-Policy: same-origin`.
- Finding 3 (missing assertions): `CoverApiTests` asserts `Cross-Origin-Resource-Policy` on a served cover, and that 404 carries neither `Cache-Control` nor `ETag`.
- Maintainer answers Q1 (only `GET` requests for covers are exempt) and Q2 (JPEG, PNG, WebP up to 5 MB) stay applied: "Anti-CSRF header" and "Validation".

### Follow-up candidates

- Remove cover images nothing refers to, and the image data of tombstoned ones. A soft delete keeps `cover_images.data`, so replaced covers stay in the database and in every backup. Best decided together with #18, which introduces replacing and deleting.

## #72

### Goal

The search results of the add series flow can show covers although the Content Security Policy only allows images of the app itself. Tsundoku loads a cover from AniList once, keeps it in memory and serves it, so the user's browser never contacts AniList. Creating a series from a result uses the cover that is already loaded.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Covers of search results load without extending the Content Security Policy | `CoverImageUrl` of the search response is a path of the app; `SecurityHeadersMiddleware` is not changed; `GET` requests for covers need no `X-CSRF` header | `AniListClientTests.SearchReturnsMappedResults` (path), `AniListApiTests.SearchCoverLoadsLikeAnImage` (integration: the returned path is requested with the cookie and without `X-CSRF`, 200) |
| Repeated requests for a cached cover cause a single download from AniList | `CoverImageCache` in `CoverImageDownloader` | `AniListCoverEndpointTests.RepeatedRequestsDownloadOnce`, `CoverImageCacheTests` |
| URLs outside of AniList's covers, invalid content types and oversized images are rejected | `AniListCoverReference`; validation of #17 | `AniListCoverReferenceTests`, `AniListCoverEndpointTests` |
| The concept describes how covers of search results are served and cached | `docs/concept.md` 8.1 and 6.2 | Review |
| Code, comments and documentation are in English | All files | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | As in #17 | As in #17 |

### Approach

**Address of a cover.** `GET /api/anilist/covers/{size}/{fileName}`. AniList returns `https://s4.anilist.co/file/anilistcdn/media/manga/cover/<size>/<file name>`, for example `large/bx30002-Cul4OeN7bYtn.jpg` (checked against the live API; `extraLarge` is in the folder `large`, `large` in `medium`). The endpoint receives only the last two parts and builds the URL itself, so no other address can be requested. Reason for not using the media ID: that would need a stored assignment or an additional, rate-limited GraphQL request after a restart, and the image behind an ID can change.

New `Features/AniList/AniListCoverReference` (`Size`, `FileName`):

- `TryCreate(size, fileName)`: size is exactly `large` or `medium`; the file name matches `[A-Za-z0-9_-]{1,100}\.[A-Za-z0-9]{1,5}` completely (anchor with `\z`, because `$` accepts a trailing line break).
- `TryParseSourceUrl(string? url)`: only `https`, host `s4.anilist.co`, that folder, no query.
- `TryParsePath(string? path)`: the inverse of `Path`; needed to get from a search result back to the AniList URL when a series is created.
- `SourceUrl` (AniList) and `Path` (endpoint).

**Search response.** `AniListMediaMapper` sets `CoverImageUrl` to the `Path` of the first recognized address of `extraLarge` and `large`, in this order. So `large` is used when `extraLarge` is missing or not recognized. If neither is recognized, it is `null` and the result is shown without a cover. The property keeps its name, its documentation comment changes. `GetMediaAsync` uses the same mapper and returns the same path.

**Cache.** New singleton `Features/Covers/CoverImageCache`, used inside `CoverImageDownloader.DownloadAsync` and keyed by URL. Both the endpoint and `CoverImageService.AddFromUrlAsync` go through the downloader, so creating a series reuses the cover. The way from a search result to the stored cover is `AniListCoverReference.TryParsePath(media.CoverImageUrl)`, then `CoverImageService.AddFromUrlAsync(reference.SourceUrl)`; `Source` is then the AniList URL. `docs/architecture.md` describes these steps, because this plan is deleted before the pull request. `TryParsePath` stays although no page or command calls it yet: the reuse is in the scope of the issue, and with it `CoverImageServiceTests` proves the whole way.

- Own `MemoryCache` instance (part of ASP.NET Core, no new package) with a `SizeLimit` of 50 MB, counted in bytes of image data. Not the shared `IMemoryCache`, because a size limit would apply to all its users. No expiry: the issue asks for a bound in size or age, and the size also bounds the memory. A full cache does not take the new image and frees space in the background (`CompactionPercentage` 0.25); the image is still served.
- The cache is in memory, not in the database: search covers are not part of the collection and do not belong into backups. After a restart, covers are loaded again.
- Simultaneous requests for one URL share one download (`ConcurrentDictionary<Uri, Lazy<Task<CoverImageContent>>>`). The shared download runs without the token of a caller; each caller waits with its own token, so a closed page does not break the download for others. Inside the shared download, look into the cache again before downloading, and store the result before removing the entry; otherwise a request arriving in between downloads twice.
- Failures are not cached; the next request tries again.

**Endpoint.** In `AniListEndpoints`. Success: the image with `Cache-Control: private, max-age=2592000` (30 days; AniList itself allows 31) and `Cross-Origin-Resource-Policy: same-origin`. Not `immutable` like #17, because some file names of AniList contain no hash (for example `medium/45483.jpg`). An invalid size or file name is 404 without a request to AniList; every `CoverImageException` is 502, as for the search. Errors carry no `Cache-Control`. Covers come from a different host than the GraphQL API, so the downloads do not pass the AniList rate limiter.

**Anti-CSRF header.** `ApiPaths.IsCoverImageRequest` also covers `GET` below `/api/anilist/covers/`. Such a request can at most load an AniList cover into the bounded cache; it changes no stored data, so the reason in section 11 of the concept holds here too.

### Data and migrations

_None._

### Localization and configuration

_None._ The cache size is a constant.

### Concept and documentation

- `docs/concept.md` 8.1: new item about covers of search results (endpoint, only AniList covers, validation of 6.2, memory cache of 50 MB, single download, browser cache, reuse when a series is created).
- `docs/concept.md` 6.2: the cover of a series is taken from this cache if it is still there.
- `docs/concept.md` 9, "Online-only features": unchanged, the search is already listed.
- `docs/architecture.md`, "AniList": the way from the search response to the endpoint, and how the creation of a series gets from `CoverImageUrl` to the stored cover: `AniListCoverReference.TryParsePath` gives the reference, its `SourceUrl` goes to `CoverImageService.AddFromUrlAsync`, which takes the image from the cache or downloads it again and leaves saving to the caller. "Covers": the cache.

### Tests

| Class | Asserts |
|---|---|
| `Features/AniList/AniListCoverReferenceTests` | Parses real URLs of both sizes; `SourceUrl` and `Path` round trip; rejects another host, `http`, `s4.anilist.co.example.com`, user info, another folder, a query, `..`, encoded slashes, a trailing line break, an unknown size, an overlong name |
| `Features/AniList/AniListClientTests` | `SearchReturnsMappedResults` expects `/api/anilist/covers/large/...` and `/medium/...`; new: with an unrecognized `extraLarge` and a recognized `large`, the path of `large` is returned; if neither is recognized, `CoverImageUrl` is `null` and the result is kept |
| `Features/AniList/AniListCoverEndpointTests` (without database) | Image, type, `Cache-Control` and `Cross-Origin-Resource-Policy`; `RepeatedRequestsDownloadOnce`; invalid size or name is 404 without a download and without `Cache-Control`; wrong type, oversized and failed download are 502 without `Cache-Control` |
| `Features/Covers/CoverImageCacheTests` | Simultaneous requests cause one download; cancelling the first caller does not affect the second; a failure is not cached; with a small limit, an image that no longer fits is served but downloaded again (the refusal is synchronous, so the test needs no waiting) |
| `Features/Covers/CoverImageServiceTests` (without database, the context only tracks) | `SeriesCoverIsTakenFromCache`: after a cover was loaded through the downloader, as the endpoint does, `TryParsePath` of the path and `AddFromUrlAsync` of its `SourceUrl` add the same data with the AniList URL as `Source`, without a second download |
| `Features/AniList/AniListApiTests` (integration) | `SearchCoverLoadsLikeAnImage`; anonymous request for a cover is 401 without a download |
| `Infrastructure/Api/ApiPathsTests` | `GET /api/anilist/covers/large/a.jpg` is exempt; `/api/anilist/search` is not |

`FakeAniListServer.SearchResult` uses `https://example.com/...` as cover addresses. They change to addresses in AniList's format, because others are now rejected on purpose. This and the expected `CoverImageUrl` in `SearchReturnsMappedResults` are the only changes to existing assertions or fixtures. `AniListEndpointsTests` additionally registers `AddTsundokuCovers()`: the new endpoint is mapped together with the search, and its service parameter must be known to the container.

### Out of scope

- The page `/series/new` and the command that creates the series: #19 and #18.
- A size setting, or a cache that survives a restart: not requested.

### Open questions

_None._

### Notes

- "Creating a series from a search result reuses the cached cover" can only be met as far as the services go, because no code creates a series yet. The plan delivers and tests the reuse; #19 has to call it as `docs/architecture.md` will describe.
- Measured on 2026-12-22 with one search (20 results): all covers answered 200 without a redirect, 15 JPEG and 5 PNG, 19 KB to 524 KB. The 50 MB therefore hold covers of many searches.

### Revision

- Finding 4 (reuse recorded only in the plan): `docs/architecture.md` states the steps from `CoverImageUrl` to `AddFromUrlAsync`. `TryParsePath` stays, and `CoverImageServiceTests.SeriesCoverIsTakenFromCache` covers these steps. See "Cache", Concept and documentation, and Tests.
- Finding 5 (fallback to `large`): the first recognized address of `extraLarge` and `large` is used. See "Search response" and `AniListClientTests`.
- Findings 2 and 3 also touch this issue: the reason for the exemption holds for the AniList covers, and `AniListCoverEndpointTests` asserts `Cross-Origin-Resource-Policy` and that a 404 has no `Cache-Control`.
- Maintainer answers Q1 and Q2 stay applied: "Anti-CSRF header", and types and limit through the validation of #17.

### Follow-up candidates

_None._

## Whole run

- No new package, environment variable, setting, migration or resource key.
- `docker info` fails in this environment: the integration tests run only in CI. The behavior is therefore tested without a database wherever possible.
- `GET` requests for covers during setup mode are still answered with 503 by `SetupModeMiddleware`; nothing to change.
- No prompt or issue text carried an intended solution beyond the scope of the issues.
