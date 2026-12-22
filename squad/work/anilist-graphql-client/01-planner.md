Role: planner
Commit: aa474fe9
Verdict: open questions

The run has one issue, so the sections below are those of #16. The approach is written for option A of the open question; what option B changes is stated there.

## Goal

The server can search AniList for manga, light novels and one-shots and returns titles, cover URL, volume count, publication status and format in Tsundoku's own terms. The same client can load a single AniList entry by its ID. When AniList limits the request rate, the server waits as long as AniList asks and then answers, instead of failing. Nothing changes on a page yet: the page that uses the search is #19.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Search returns mapped results | `AniListClient.SearchAsync`, `AniListMediaMapper`, `GET /api/anilist/search` | `AniListClientTests.SearchReturnsMappedResults`, `AniListClientTests.SearchRequestsMangaFormats`, `AniListEndpointsTests.SearchReturnsResults`, `AniListApiTests.SignedInUserCanSearch` |
| HTTP 429 responses are retried after the indicated delay | Retry strategy in `AniListExtensions`, delay from `AniListRateLimiter` | `AniListResilienceTests.TooManyRequestsIsRetriedAfterIndicatedDelay` (seconds and HTTP date) |
| English only | All new code and documentation; no localized resources | Review |
| Formatter, warning-free build, tests | Implementer's and reviewer's final run | `reihitsu-format --check`, `dotnet build -c Release`, `dotnet test -c Release --filter "Category!=Integration"` |

## Approach

### Shared (`src/Tsundoku.Shared`)

- `Features/Series/SeriesType.cs`: `Manga`, `LightNovel`.
- `Features/Series/PublicationStatus.cs`: `NotYetReleased`, `Releasing`, `Finished`, `Hiatus`, `Cancelled` (one to one with AniList's `MediaStatus`).
- `Features/AniList/AniListMediaFormat.cs`: `Manga`, `Novel`, `OneShot`.
- `Features/AniList/AniListMediaResponse.cs`: `int Id`, `SeriesType Type`, `AniListMediaFormat Format`, `string? TitleRomaji`, `string? TitleEnglish`, `string? TitleNative`, `string? CoverImageUrl`, `int? VolumeCount`, `PublicationStatus? PublicationStatus`.

The enums carry `JsonStringEnumConverter<T>` like `SetupError`. `Type` and `Format` are both returned because #19 shows the format, while the series only stores the type. Search and details return the same DTO because the issue asks for the same fields. The two series enums live in `Features/Series` because they belong to the series, not to AniList; `Tsundoku.Data` already references `Tsundoku.Shared`.

### Server (`src/Tsundoku.Server/Features/AniList`)

| File | Content |
|---|---|
| `AniListClient.cs` | Typed client. `Task<IReadOnlyList<AniListMediaResponse>> SearchAsync(string query, CancellationToken)` and `Task<AniListMediaResponse?> GetMediaAsync(int id, CancellationToken)`; `null` for AniList's 404 |
| `AniListQueries.cs` | The two GraphQL documents as constants |
| `AniListMediaMapper.cs` | Wire model to `AniListMediaResponse` |
| `AniListException.cs` | The only failure the client reports. `TimeSpan? RetryAfter` is set when AniList limited the rate |
| `AniListRateLimiter.cs` | Singleton with the shared rate limit state (`TimeProvider`, `Lock`) |
| `AniListRateLimitHandler.cs` | `DelegatingHandler` that waits while the limiter blocks. Separate from the state, because `IHttpClientFactory` recreates handlers |
| `AniListExtensions.cs` | `AddTsundokuAniList(this IServiceCollection)`: client, handlers, pipeline, constants |
| `AniListEndpoints.cs` | `MapAniListEndpoints(this RouteGroupBuilder api)`, group `/anilist` |
| `Protocol/*.cs` | Wire model, one internal sealed class per file: request (query, variables), generic response with `Data`, search data, page, media data, media, title, cover image |

`Program.cs` calls `AddTsundokuAniList()` after `AddTsundokuSetup()`; `ApiExtensions.MapTsundokuApi` calls `api.MapAniListEndpoints()` before the catch-all route.

**Queries.** Search: `Page(page: 1, perPage: 20) { media(search: $search, type: MANGA, format_in: [MANGA, NOVEL, ONE_SHOT], sort: [SEARCH_MATCH]) { ... } }`. Details: `Media(id: $id, type: MANGA, format_in: [MANGA, NOVEL, ONE_SHOT]) { ... }`. Fields of both: `id title { romaji english native } format status volumes coverImage { extraLarge large }`. User input only travels in GraphQL variables. The details query repeats `format_in`, so an ID of another kind is "not found" and never reaches the mapper.

**Mapping.** `NOVEL` becomes `LightNovel`; `MANGA` and `ONE_SHOT` become `Manga`. Format and status are strings in the wire model. An unknown or missing status maps to `null`; an unknown format raises `AniListException`, because both queries filter by format. The cover is `extraLarge`, falling back to `large`, since #17 stores it.

**Client registration.** Base address `https://graphql.anilist.co` as a constant, not a setting; tests replace it by registering the client's base address again. Redirects are not followed, the response is limited to 1 MB, and `HttpClient.Timeout` is 100 s. That timeout must be longer than the pipeline's 90 s, and it covers reading the body, which happens outside the handlers.

**Pipeline**, from the outside in:

1. `AddResilienceHandler`: total timeout 90 s, then retry with at most 3 retries. It handles what `HttpClientResiliencePredicates.IsTransient` handles (network errors, timeouts, 408, 429, 5xx), except a 429 whose delay is over 60 s. A `DelayGenerator` returns the indicated delay for a 429 and `null` otherwise, which means exponential backoff from 1 s with jitter.
2. `AddHttpMessageHandler<AniListRateLimitHandler>`.
3. `AddResilienceHandler`: timeout of 10 s per attempt. It sits inside the rate limit handler, so waiting does not count as an attempt timing out.

Both resilience handlers set `builder.TimeProvider` from the service provider. `AddTsundokuAniList` uses `TryAddSingleton(TimeProvider.System)`, as the database registration does. Retrying `POST` is safe because every request is a read-only query.

**Rate limiter.**

- The delay of a 429 is `Retry-After`, as seconds or HTTP date, never negative; without the header it is 60 s, AniList's window. One method computes it for the retry, the limiter and the exception.
- After a 429, all requests are blocked for that delay, so parallel searches do not each collect their own 429.
- `X-RateLimit-Remaining: 0` on any other response blocks until 60 s after the first response of the current window. The window is tracked locally because AniList does not send its reset time on successful responses (see Notes).
- The handler waits for the block with `Task.Delay(delay, timeProvider, cancellationToken)` and checks again afterwards. If the block is longer than 60 s, it answers with its own 429 and the remaining `Retry-After`, without contacting AniList. The retry then treats it like a real one and gives up.

**Failures.** The client turns these into `AniListException`: a non-success status (except 404 in `GetMediaAsync`), `HttpRequestException`, `TimeoutRejectedException`, a `TaskCanceledException` the caller did not request, `JsonException`, and a response without the expected `data`. It logs a warning with the status code, never the search text. Cancellation by the caller passes through.

**Endpoint** `GET /api/anilist/search?query=`:

| Situation | Response |
|---|---|
| Results, or none | `200` with a JSON array |
| `query` missing or blank | `400`; the value is trimmed before the search |
| Rate limit outlasts the retries | `503` with `Retry-After` in whole seconds, rounded up |
| Any other AniList failure | `502` |
| Not signed in | `401`, from the API group |

A `503` does not trigger the client's setup redirect, which also requires the header `X-Setup-Required` (`AccountService.cs:143`). Media details get no endpoint: the issue lists only the search endpoint, and #19 creates series through a command on the server.

### Packages

`Microsoft.Extensions.Http.Resilience` 11.1.0 in `Directory.Packages.props` and `Tsundoku.Server.csproj` (see Open questions).

## Data and migrations

_None._

## Localization and configuration

_None._ There is no UI text and no new setting. The search needs no AniList API client.

## Concept and documentation

- `docs/concept.md` 8.1, search bullet: the query is `Page { media(...) }`, because `Media(...)` returns only one entry. Name `GET /api/anilist/search?query=` and the mapping of formats to `Type`.
- `docs/concept.md` 8.1, rate limit bullet: a 429 is retried after `Retry-After`, up to 60 s per wait and 90 s in total; requests pause when `X-RateLimit-Remaining` reaches 0; the endpoint answers `503` with `Retry-After` when that is not enough and `502` for other failures.
- `docs/concept.md` 6.2, `Series`: list the values of `PublicationStatus`, as is done for `Type`.
- `docs/architecture.md`: a short section "AniList" with the order of the pipeline and why the rate limit state is shared.

## Tests

All in `tests/Tsundoku.Server.Tests/Features/AniList`. Only `AniListApiTests` needs Docker.

**Helpers**

- `FakeAniListServer`: wraps WireMock, like `FakeOidcProvider`. Stubs responses and exposes the received requests.
- `TimerRecordingTimeProvider`: derives from `FakeTimeProvider`, overrides `CreateTimer` and records each due time after creating the timer. A test waits until the expected delay is recorded before it advances the clock, so it neither sleeps nor races.

The client under test comes from `AddTsundokuAniList()` with the base address and `TimeProvider` replaced, so the registered pipeline is what is tested.

**`AniListClientTests`**

- `SearchReturnsMappedResults`: a response with a manga, a novel and a one-shot yields all fields, the right `Type` and `Format`, and `null` for unknown volumes and missing titles.
- `SearchRequestsMangaFormats`: the request is a `POST` with the search text in the variables and `type` and `format_in` in the query.
- `StatusIsMapped` (theory): all five statuses; an unknown one gives `null`.
- `SearchWithoutHitsReturnsEmptyList`.
- `GetMediaReturnsMappedMedia` and `GetMediaReturnsNullForUnknownId` (404 with AniList's error body).
- `InvalidResponseIsReported` (theory): 400, invalid JSON, `data: null`, unknown format; each raises `AniListException` without `RetryAfter`.

**`AniListResilienceTests`**

- `TooManyRequestsIsRetriedAfterIndicatedDelay` (theory: seconds, HTTP date): 429 with 30 s, then 200. One request after 29 s; the second request and the result after 30 s.
- `TooManyRequestsWithoutDelayWaitsOneWindow`: 60 s.
- `LongDelayIsNotRetried`: `Retry-After: 300` raises `AniListException` with that `RetryAfter` after one request; the next call fails without a further request.
- `TooManyRequestsBlocksOtherRequests`: a second call during the wait sends nothing until the delay is over.
- `ExhaustedLimitDelaysNextRequest`: 200 with `X-RateLimit-Remaining: 0`; the next call sends nothing until 60 s have passed.
- `ServerErrorIsRetried`: 500, then 200.
- `PersistentServerErrorIsReported`: four requests, then `AniListException`.

**`AniListEndpointsTests`** (`WebApplication` with `UseTestServer`, the real `AddTsundokuAniList` and `MapAniListEndpoints`, no database)

- `SearchReturnsResults`: `200`; enums are serialized as strings.
- `BlankQueryIsRejected` (theory: missing, empty, spaces): `400`, no request to AniList.
- `RateLimitIsReported`: `503` with `Retry-After`.
- `AniListFailureIsReported`: `502`.

**`AniListApiTests`** (`Category=Integration`, `TsundokuApplicationFactory`, `BrowserSignIn`)

- `SignedInUserCanSearch`: the full application returns mapped results.
- `AnonymousSearchIsRejected`: `401`, no request to AniList.

`AniListApiTests` replaces the base address through `WithWebHostBuilder` and `ConfigureTestServices`.

## Out of scope

- The page `/series/new` and its texts, including the offline notice: #19.
- Downloading covers: #17. Entities: #15.
- OAuth, reading progress and batched queries: #30 and #31.
- Caching search results: neither the issue nor the concept asks for it.

## Open questions

**May the server use the NuGet package `Microsoft.Extensions.Http.Resilience`?** The issue asks for a "resilience pipeline" but names no package, and a new dependency is the maintainer's decision.

- **A, use the package (recommended).** It is Microsoft's standard package for retries and timeouts of `HttpClient`, MIT-licensed, and built on Polly. #33 will call three more external APIs and could reuse it. It brings further packages into the image, among them three Polly packages and Microsoft's telemetry and compliance packages.
- **B, no new package.** Retries, backoff and timeouts are written by hand in `AniListRateLimitHandler`. The image stays smaller, but the project maintains and tests that logic itself. `Microsoft.Extensions.Http` is already available.

Users see the same behavior either way. With B, `AniListExtensions` registers a single handler, which also holds the retry loop and the timeouts; the other files, the documentation and the test cases stay the same.

## Notes

- #10 is closed; the API group already requires a signed-in user.
- Checked against the live AniList API on 2026-12-22, without an account:
  - The search query with `Page` works, also without a `User-Agent` header.
  - `volumes` is `null` for ongoing series.
  - An unknown ID gives HTTP 404 with an `errors` array and `data.Media: null`.
  - Successful responses carry `X-RateLimit-Limit: 30` and `X-RateLimit-Remaining`, but no `X-RateLimit-Reset`.
  - `MediaStatus` has exactly the five values mapped above.
  - A real 429 was not provoked.
- The search does not filter adult titles, because the query in the concept has no such filter. AniList returned entries for `isAdult: true` without an account, so they can appear in results.
- A rate-limited search can take up to 90 s. This follows from the criterion to wait for the indicated delay. A reverse proxy with a shorter timeout ends the request earlier.
- #15 also lists `SeriesType` in its scope and is still open. It should use the enum added here.
- Package and test technique were tried outside the repository:
  - The solution at this commit builds with the package without warnings.
  - A test program with the same handler order, WireMock and a recording `FakeTimeProvider` sent one request after 29 s and the second after 30 s.
- Docker is not available in this session, so `AniListApiTests` can only run in CI.

## Revision

_N/A._

## Follow-up candidates

- For #19: the Content Security Policy only allows images from `'self' data: blob:` (`SecurityHeadersMiddleware.cs:20`). The browser will therefore block AniList covers (`https://s4.anilist.co/...`) in the search results. #19 has to decide between extending the policy and serving the previews through the server; section 6.2 of the concept says covers are not hotlinked.
