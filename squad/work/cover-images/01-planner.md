Role: planner
Commit: bc4da633340ca0d6f7d54e60183220a822ee1a57
Verdict: open questions

Q1 and Q2 (under #17) need the maintainer; both also apply to #72. The plan is written with the recommended answers; each question says what changes otherwise. Implement #17 first, then #72.

## #17

### Goal

Covers of series and volumes are stored in Tsundoku's own database and served by Tsundoku itself, so they are part of every backup and no third party is contacted when the collection is displayed. A user can also supply an own image as cover. Images of the wrong kind or size are never stored. No page changes in this run; the pages that show or upload covers are #19 to #22.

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
| `CoverImageService` | Scoped, uses `TsundokuDbContext` and the downloader: `CoverImage Add(CoverImageContent, string? source)`, `Task<CoverImage> AddFromUrlAsync(Uri url, CancellationToken)`, `Task<CoverImage?> FindAsync(Guid id, CancellationToken)` |
| `CoverEndpoints` | `GET /api/covers/{id:guid}`, `POST /api/covers` |
| `CoverExtensions` | `AddTsundokuCovers`, constants for size limit and timeout |

`src/Tsundoku.Shared/Features/Covers/CoverImageResponse.cs` holds the `Id` returned by the upload.

**Validation.** The declared media type (parameters ignored, case-insensitive) must be `image/jpeg`, `image/png` or `image/webp`, and the data must start with the signature of one of the three. The stored `ContentType` is the one the signature identifies, never the declared one. Reason: the header of an upload is chosen by the client, and the stored type is sent back from the app's own origin. SVG is therefore excluded, because it can contain script. Limit: 5 MB (5 * 1024 * 1024 bytes); exactly the limit is accepted.

**Download.** Same setup as `OidcDiscoveryValidator` in `SetupExtensions`: `AllowAutoRedirect = false`, `MaxResponseContentBufferSize` = limit, `Timeout` 30 seconds (covers the body, because the response is buffered). Only absolute `https` URLs are accepted, anything else is an `ArgumentException`. Error mapping: `HttpRequestException` with `HttpRequestError.ConfigurationLimitExceeded` becomes `TooLarge` (checked on SDK 11.0.101 with and without a declared length), other `HttpRequestException`, a timeout and a non-success status become `DownloadFailed`; cancellation by the caller passes through. Failures are logged as warnings. No retry. The documentation comment states that URLs must come from the server's own providers, never from a client.

**Saving.** `Add` and `AddFromUrlAsync` add the entity to the context and leave `SaveChangesAsync` to the caller. Reason: a command that creates a series has to save series and cover together, and the trigger of a synchronized table holds a global lock until commit, so no download may run inside a transaction. `Id` is generated when the entity is added, so the caller can set `CoverImageId` immediately. `Source` is the download URL, or `null` for an upload.

**Serving.** `FindAsync` reads without tracking; the soft-delete filter turns a tombstone into 404. A success carries `Cache-Control: private, max-age=31536000, immutable`, `ETag: "<id>"` and `Cross-Origin-Resource-Policy: same-origin`. A matching `If-None-Match` is answered with 304, which `Results.Bytes(..., entityTag:)` does itself. Errors carry no cache headers. `private`, because the endpoint requires a signed-in user and a shared proxy cache would bypass that. The ID is sufficient as ETag because `Data` never changes: a new cover is always a new `CoverImage` with a new ID. State this in the documentation comment of the entity `CoverImage`.

**Upload.** The request body of `POST /api/covers` is the image itself, `Content-Type` its media type. It is rejected on `Content-Length` over the limit, and the body is read only up to limit + 1 bytes, because the length can be missing. Answers: 201 with `Location` and `CoverImageResponse`; 413 `TooLarge`; 415 `InvalidContentType` (also for an empty body). The endpoint saves the image unassigned; assigning it to a series or volume is a command of #18 and #22, which refers to the ID. Reason for an endpoint instead of a command: the issue asks for the upload before the command API exists, and image data does not belong into a JSON command. Raw body instead of `multipart/form-data`, because there is no other field and form binding would require the antiforgery middleware the app does not use.

**Anti-CSRF header (Q1).** `AntiCsrfMiddleware` rejects every `/api` request without `X-CSRF: 1`, and an `<img>` element cannot send a header, so covers would be answered with 400. Add `ApiPaths.IsCoverImageRequest(HttpRequest)`: true for `GET` below `/api/covers/`; #72 adds `/api/anilist/covers/`. The middleware lets these requests pass. It runs before routing, so a path check is used instead of endpoint metadata. `POST /api/covers` still needs the header.

### Data and migrations

_None._ `CoverImage`, its table and its trigger exist (`20261222180647_AddCollectionEntities`); the column lengths (100 and 2048) are sufficient.

### Localization and configuration

_None._ The endpoints answer with status codes only; texts come with the pages (#22). Limit and types are constants, not settings.

### Concept and documentation

- `docs/concept.md` 6.2, paragraph about cover images: `GET /api/covers/{id}` and its cache headers; a stored image never changes; allowed types and limit; `POST /api/covers` and that a command assigns the image afterwards.
- `docs/concept.md` 9, "Push": image data is not part of a command; the client data layer uploads it first and the command refers to the ID.
- `docs/concept.md` 11, "Anti-CSRF": the exception for `GET` requests for covers and why it is safe (read-only, session cookie is `SameSite=Strict`).
- `docs/architecture.md`: step 3 of the request pipeline names the exception; new section "Covers".
- `docs/operations.md`, "Reverse proxy": replace "a few megabytes (cover images are uploaded later)" with at least 5 MB for cover images.

### Tests

Project `tests/Tsundoku.Server.Tests`. New helper `Features/Covers/FakeCoverServer`: a stubbed primary `HttpMessageHandler` that records requests, answers per URL and can hold a response back, with `ConfigureClient(IServiceCollection)` like `FakeAniListServer`. WireMock is not used here, because the downloader only accepts `https`.

| Class | Asserts |
|---|---|
| `Features/Covers/CoverImageContentTests` | JPEG, PNG and WebP are accepted; the type of the signature wins over a different allowed declared type; `text/html`, `image/svg+xml`, `image/gif`, a missing type, HTML declared as `image/png` and empty data are `InvalidContentType`; limit accepted, limit + 1 `TooLarge` |
| `Features/Covers/CoverImageDownloaderTests` | Returns the image; oversized with and without `Content-Length` is `TooLarge`; wrong type is `InvalidContentType`; 404, a redirect, a connection failure and a timeout are `DownloadFailed`; cancellation passes through; an `http` or relative URL is refused without a request |
| `Features/Covers/CoverEndpointsTests` (test server without database, modelled on `AniListEndpointsTests`) | Upload over the limit is 413 with and without `Content-Length`; wrong type and empty body are 415. The rejections happen before the database is used, so a context with an unused connection string is sufficient |
| `Features/Covers/CoverApiTests` (`Category=Integration`) | `DownloadedCoverIsServed` (bytes, type, `Source`, `Cache-Control`, `ETag`, no `X-CSRF` sent); `UploadedCoverIsServed` (201, `Location`, `Source` is null); `If-None-Match` gives 304; unknown and tombstoned ID give 404; anonymous `GET` and `POST` give 401; rejected upload stores no row; `POST` without `X-CSRF` gives 400 |
| `Infrastructure/Api/ApiPathsTests` | `IsCoverImageRequest` is true for `GET /api/covers/<id>`; false for `POST`, `/api/covers`, `/api/coversx/1`, `/api/account/me` |

`AuthenticationTests.ApiRequestWithoutCsrfHeaderIsRejected` stays unchanged and proves that other paths still need the header.

### Out of scope

- Assigning a cover to a series or volume and tombstoning a replaced cover: commands, #18.
- Every page and the client side of the upload: #19 to #22.
- Resizing or re-encoding images: not requested, would need a new dependency.
- Covers in the change feed or in IndexedDB: #18 and #38.

### Open questions

**Q1. May images be loaded without the anti-CSRF header?** (also decides #72) The concept (section 11) requires `X-CSRF: 1` on all `/api` requests, and a normal image element cannot send it.

- **A (recommended): exempt `GET` requests for covers only.** Covers work as ordinary images, with the browser's own caching and lazy loading. They still require a signed-in user. The requests change no data, and the session cookie is not sent for requests from other sites. The concept is updated.
- **B: keep the rule without exception.** Pages have to load every cover through code and display it from memory. Users see covers appear later, and #19 to #22 each depend on an additional JavaScript part. In the plan, `IsCoverImageRequest` and its tests are dropped; the endpoints stay the same.

**Q2. Which images may be stored as a cover?** The issue asks for a limit and a type check but names no values, and the concept has none.

- **A (recommended): JPEG, PNG and WebP up to 5 MB.** The 20 AniList covers sampled for this plan are JPEG or PNG and at most about 0.5 MB. A large phone photo can exceed 5 MB and would be refused. Every cover is later copied to every device for offline use, which favours a small limit.
- **B: the same types up to 10 MB.** Nearly every phone photo is accepted; database, backups and offline storage grow faster, and the reverse proxy must allow 10 MB.

A different answer only changes constants, test values and the documented limit.

### Notes

- The issue names no endpoint for the upload; `POST /api/covers` is this plan's decision, see "Upload".
- `AddFromUrlAsync` has no caller in production until #18 and #19 create series. The integration test calls it directly.
- An upload whose assigning command never arrives leaves an unreferenced row.
- #33 may need redirects for Open Library covers; the downloader refuses them.

### Revision

_N/A._

### Follow-up candidates

- Remove cover images nothing refers to, and the image data of tombstoned ones. A soft delete keeps `cover_images.data`, so replaced covers stay in the database and in every backup. Best decided together with #18, which introduces replacing and deleting.

## #72

### Goal

The search results of the add series flow can show covers although the Content Security Policy only allows images of the app itself. Tsundoku loads a cover from AniList once, keeps it in memory and serves it, so the user's browser never contacts AniList. Creating a series from a result uses the cover that is already loaded.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Covers of search results load without extending the Content Security Policy | `CoverImageUrl` of the search response is a path of the app; `SecurityHeadersMiddleware` is not changed; exemption of Q1 | `AniListClientTests.SearchReturnsMappedResults` (path), `AniListApiTests.SearchCoverLoadsLikeAnImage` (integration: the returned path is requested with the cookie and without `X-CSRF`, 200) |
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
- `TryParsePath(string? path)`: the inverse of `Path`.
- `SourceUrl` (AniList) and `Path` (endpoint).

**Search response.** `AniListMediaMapper` sets `CoverImageUrl` to `Path`, or to `null` if AniList returns an address that is not recognized; the result is then shown without a cover. The property keeps its name, its documentation comment changes. `GetMediaAsync` uses the same mapper and returns the same path.

**Cache.** New singleton `Features/Covers/CoverImageCache`, used inside `CoverImageDownloader.DownloadAsync` and keyed by URL. Both the endpoint and `CoverImageService.AddFromUrlAsync` go through the downloader, so creating a series reuses the cover without further code. #19 calls `AniListCoverReference.TryParsePath(media.CoverImageUrl)` and `AddFromUrlAsync(reference.SourceUrl)`; `Source` is then the AniList URL.

- Own `MemoryCache` instance (part of ASP.NET Core, no new package) with a `SizeLimit` of 50 MB, counted in bytes of image data. Not the shared `IMemoryCache`, because a size limit would apply to all its users. No expiry: the issue asks for a bound in size or age, and the size also bounds the memory. A full cache does not take the new image and frees space in the background (`CompactionPercentage` 0.25); the image is still served.
- The cache is in memory, not in the database: search covers are not part of the collection and do not belong into backups. After a restart, covers are loaded again.
- Simultaneous requests for one URL share one download (`ConcurrentDictionary<Uri, Lazy<Task<CoverImageContent>>>`). The shared download runs without the token of a caller; each caller waits with its own token, so a closed page does not break the download for others. Inside the shared download, look into the cache again before downloading, and store the result before removing the entry; otherwise a request arriving in between downloads twice.
- Failures are not cached; the next request tries again.

**Endpoint.** In `AniListEndpoints`. Success: the image with `Cache-Control: private, max-age=2592000` (30 days; AniList itself allows 31) and `Cross-Origin-Resource-Policy: same-origin`. Not `immutable` like #17, because some file names of AniList contain no hash (for example `medium/45483.jpg`). An invalid size or file name is 404 without a request to AniList; every `CoverImageException` is 502, as for the search. Errors carry no cache headers. Covers come from a different host than the GraphQL API, so the downloads do not pass the AniList rate limiter.

**Anti-CSRF header.** `ApiPaths.IsCoverImageRequest` also covers `GET` below `/api/anilist/covers/` (Q1).

### Data and migrations

_None._

### Localization and configuration

_None._ The cache size is a constant.

### Concept and documentation

- `docs/concept.md` 8.1: new item about covers of search results (endpoint, only AniList covers, validation of 6.2, memory cache of 50 MB, single download, browser cache, reuse when a series is created).
- `docs/concept.md` 6.2: the cover of a series is taken from this cache if it is still there.
- `docs/concept.md` 9, "Online-only features": unchanged, the search is already listed.
- `docs/architecture.md`, "AniList": the way from the search response to the cover; "Covers": the cache.

### Tests

| Class | Asserts |
|---|---|
| `Features/AniList/AniListCoverReferenceTests` | Parses real URLs of both sizes; `SourceUrl` and `Path` round trip; rejects another host, `http`, `s4.anilist.co.example.com`, user info, another folder, a query, `..`, encoded slashes, a trailing line break, an unknown size, an overlong name |
| `Features/AniList/AniListClientTests` | `SearchReturnsMappedResults` expects `/api/anilist/covers/large/...` and `/medium/...`; new: an unknown cover address gives `null` and keeps the result |
| `Features/AniList/AniListCoverEndpointTests` (without database) | Image, type and `Cache-Control`; `RepeatedRequestsDownloadOnce`; invalid size or name is 404 without a download; wrong type, oversized and failed download are 502 without `Cache-Control` |
| `Features/Covers/CoverImageCacheTests` | Simultaneous requests cause one download; cancelling the first caller does not affect the second; a failure is not cached; with a small limit, an image that no longer fits is served but downloaded again (the refusal is synchronous, so the test needs no waiting) |
| `Features/Covers/CoverImageServiceTests` (without database, the context only tracks) | After the cover was served by the endpoint's path through the downloader, `AddFromUrlAsync` adds the same data and `Source` without a second download |
| `Features/AniList/AniListApiTests` (integration) | `SearchCoverLoadsLikeAnImage`; anonymous request for a cover is 401 without a download |
| `Infrastructure/Api/ApiPathsTests` | `GET /api/anilist/covers/large/a.jpg` is exempt; `/api/anilist/search` is not |

`FakeAniListServer.SearchResult` uses `https://example.com/...` as cover addresses. They change to addresses in AniList's format, because others are now rejected on purpose. This and the expected `CoverImageUrl` in `SearchReturnsMappedResults` are the only changes to existing assertions or fixtures. `AniListEndpointsTests` additionally registers `AddTsundokuCovers()`: the new endpoint is mapped together with the search, and its service parameter must be known to the container.

### Out of scope

- The page `/series/new` and the command that creates the series: #19 and #18.
- A size setting, or a cache that survives a restart: not requested.

### Open questions

Q1 and Q2 of #17 apply to this issue as well; no others.

### Notes

- "Creating a series from a search result reuses the cached cover" can only be met as far as the services go, because no code creates a series yet. The plan delivers and tests the reuse; #19 has to call it as described under "Cache".
- Measured on 2026-12-22 with one search (20 results): all covers answered 200 without a redirect, 15 JPEG and 5 PNG, 19 KB to 524 KB. The 50 MB therefore hold covers of many searches.

### Revision

_N/A._

### Follow-up candidates

_None._

## Whole run

- No new package, environment variable, setting, migration or resource key.
- `docker info` fails in this environment: the integration tests run only in CI. The behavior is therefore tested without a database wherever possible.
- `GET` requests for covers during setup mode are still answered with 503 by `SetupModeMiddleware`; nothing to change.
- No prompt or issue text carried an intended solution beyond the scope of the issues.
