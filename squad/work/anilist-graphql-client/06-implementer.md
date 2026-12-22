Role: implementer
Commit: a6149730f800557a3a0d18192ae6eb7f3f88d7e6
Verdict: done

The run has one issue, so the sections below are those of #16.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/AniList/AniListClient.cs`, `AniListQueries.cs`, `AniListMediaMapper.cs`, `AniListException.cs`, `Protocol/*.cs` | Client for the search and the media details, GraphQL documents, mapping, the reported failure, wire model | Mapped results |
| `src/Tsundoku.Server/Features/AniList/AniListExtensions.cs`, `AniListRateLimiter.cs`, `AniListRateLimitHandler.cs` | Registration, retry and timeouts, shared rate limit state, waiting | Retry after 429 |
| `src/Tsundoku.Server/Features/AniList/AniListEndpoints.cs`, `Infrastructure/Api/ApiExtensions.cs`, `Program.cs` | `GET /api/anilist/search?query=` | Mapped results |
| `src/Tsundoku.Shared/Features/AniList/*.cs`, `Features/Series/*.cs` | DTO and enums | Mapped results |
| `Directory.Packages.props`, `Tsundoku.Server.csproj` | `Microsoft.Extensions.Http.Resilience` 11.1.0, approved in `00-lead.md` | Retry after 429 |
| `docs/concept.md` 6.2 and 8.1, `docs/architecture.md`, `docs/operations.md` | As planned; note #7 of `05-plan-reviewer.md` is applied: the wait and one further attempt have to fit into the 90 s | Documentation |
| `tests/Tsundoku.Server.Tests/Features/AniList/*.cs` | Tests and two helpers; note #8 is applied: `AniListApiTests` uses the browser client options and `CreateApiRequest` | Tests |

## Deviations from the plan

All are internal:

- The generic response is in `Protocol/AniListResponse{TData}.cs`, the file name `RH4001` requires for a generic type.
- The 429 created by `AniListRateLimitHandler` carries `Retry-After` as the date on which the block ends, not as seconds. The retry, the exception and the endpoint read it through `GetRetryDelay` like any other date.
- A `null` entry in AniList's `media` list, which its schema allows, is skipped.
- **Order of work:** the production code was written before the tests, not after them as the role file asks. To show that the tests detect missing behavior, the mutations listed under "Tests" were run.

## Tests

New: `AniListClientTests`, `AniListResilienceTests`, `AniListEndpointsTests` (38 test cases, no Docker) and `AniListApiTests` (2, `Category=Integration`), with every test the plan names. Helpers: `FakeAniListServer`, `TimerRecordingTimeProvider`.

- The 38 cases passed in 8 of 8 repeated runs of the final version.
- Disposing the services waits for running requests on the controlled clock. `AniListResilienceTests` therefore cancels its searches before disposing, and a search fails after 30 s of real time. Without this, a failing test hung instead of failing.

Mutations, tried in a copy outside the repository. The first two ran against the final tests; the others ran before the 30 s limit was added:

| Removed or changed | Failing tests |
|---|---|
| Check that a wait fits | 5: `LongDelayIsNotRetried`, `WaitingRequestIsReportedWhenLimitPersists`, three cases of `PersistentRateLimitIsReported` |
| Indicated delay of a 429 (plain backoff instead) | 11 of `AniListResilienceTests` |
| Rest of the window (always 60 s instead) | `ExhaustedLimitDelaysNextRequestUntilWindowEnds` |
| `AniListRateLimitHandler` | `ExhaustedLimitDelaysNextRequestUntilWindowEnds`, `LongDelayIsNotRetried`, `TooManyRequestsBlocksOtherRequests` |
| Attempt timeout | `SlowAttemptIsRetried` |
| Check of the caller's token (before the cancellation in the tests was reworked) | `CancellationByCallerPassesThrough` |

## Checks run

- `dotnet tool run reihitsu-format --force -- src tests`: 0 files changed. `dotnet tool run reihitsu-format --check`: exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 83 passed, server 129 passed, none failed or skipped.
- **Not run as designed:** the integration tests, because Docker is not available.
- **Substitute for them:** in a copy outside the repository, `PostgreSqlFixture` was pointed at one local PostgreSQL 16 server (CI uses one container of version 18 per test class).
  - All server tests except the container tests passed in 6 of 6 runs (231 each), including both `AniListApiTests`.
  - Earlier runs of that copy failed two tests each. The failures with captured output were `too many clients already`: one server with the default of 100 connections served all test classes. With `max_connections=1000` no run failed.
- **Not run at all:** the tests matching `FullyQualifiedName~Container`, which need Docker (`ContainerImageTests`, `PostgreSqlContainerTests`).
- **Live AniList API:** the search document, sent with `curl`, returned the expected fields. The details document was only answered with 429, so it was not confirmed. The C# client itself was not run against the live API.

## Repairs

_N/A._

## Follow-up candidates

- A real 429 of AniList was seen. It carried `X-RateLimit-Remaining: 0` and `X-RateLimit-Reset` (Unix time in seconds). Whether it also carried `Retry-After` was not recorded, because the output was filtered. If it can be missing, the client waits 60 s although the reset time may be nearer; using `X-RateLimit-Reset` as the fallback would shorten that wait.
