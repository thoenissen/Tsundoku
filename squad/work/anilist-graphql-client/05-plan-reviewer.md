Role: plan-reviewer
Commit: e25ecb7b06065ccd93fee33161f78d314e5bb578
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 7 | note | Concept and documentation, rate limit bullet | The planned text says a 429 is retried "as long as the wait fits into the 90 s". The rule also reserves 10 s for the attempt, so the longest wait is 80 s. | "Waiting has to fit"; in the trial a wait of 80 s is retried and one of 81 s is not | Say that the wait and one further attempt have to fit into the 90 s. |
| 8 | note | Tests: `AniListApiTests` | `WithWebHostBuilder` returns a `WebApplicationFactory<Program>`, which has no `CreateBrowserClient()`. Requests without the anti-CSRF header get `400`, also for `GET`, so `AnonymousSearchIsRejected` needs the header to see its `401`. These tests only run in CI, so a mistake here shows up late. | `TsundokuApplicationFactory.cs` (`CreateBrowserClient`, `CreateApiRequest`), `AntiCsrfMiddleware.cs` | Create the client with the same `WebApplicationFactoryClientOptions` and build the requests with `TsundokuApplicationFactory.CreateApiRequest`. |

## Previous findings

- #1: closed. A wait only starts when it and one attempt fit into the remaining time, so a persistent limit ends in a 429 with its delay. `PersistentRateLimitIsReported` and `WaitingRequestIsReportedWhenLimitPersists` cover the retry and the handler. The plan's table was reproduced, see "Checked".
- #2: closed. `ExhaustedLimitDelaysNextRequestUntilWindowEnds` exhausts the limit 20 s into the window and expects the remaining 40 s, so a fixed block of 60 s would fail it.
- #3: closed. `SlowAttemptIsRetried`, `ConnectionFailureIsReported`, `CancellationByCallerPassesThrough` and `ClientTimeoutIsReported` were added.
- #4: closed. `docs/operations.md`, "Reverse proxy", will state the 100 s.
- #5: closed. The search bullet of concept section 8.1 will name the limit of 20 and the missing paging.
- #6: closed. It needs no change to the plan; `00-lead.md` lists it for #19.

## Maintainer questions

_None._

## Checked

- **Coverage:** compared every scope item and criterion of #16 (no comments) with the plan. Each has a file and a named test. Media details without an endpoint matches the issue, which lists only the search endpoint.
- **Premise:** read `Program.cs`, `ApiExtensions.cs`, `SetupExtensions.cs`, `DatabaseServiceCollectionExtensions.cs`, `SetupError.cs`, `AntiCsrfMiddleware.cs`, `FakeOidcProvider.cs`, `TsundokuApplicationFactory.cs`, the signatures in `BrowserSignIn.cs` and the `503` check in `AccountService.cs`. The plan's statements hold. WireMock.Net and `FakeTimeProvider` are already referenced by the test project. #10 is closed.
- **Pipeline:** wrote a separate trial with package 11.1.0, the planned handler order, the deadline in `HttpRequestMessage.Options`, a limiter, a `FakeTimeProvider` and a stub that always answers 429. Every case ended in a 429 with the full delay:

  | `Retry-After` | Requests | Ends after |
  |---|---|---|
  | missing | 2 | 60 s |
  | 60 | 2 | 60 s |
  | 40 | 3 | 80 s |
  | 30 | 3 | 60 s |
  | 20 | 4 | 60 s |
  | 80 | 2 | 80 s |
  | 81 | 1 | 0 s |

  `GetRequestMessage()` compiles with warnings as errors, and `HttpClient.Timeout` keeps its 100 s next to `AddResilienceHandler`.
- **Package:** a clone of this commit with the package added to `Directory.Packages.props` and `Tsundoku.Server.csproj` builds in Release with 0 warnings. The maintainer's approval is in `00-lead.md`.
- **AniList:** ran the search query with `SEARCH_MATCH` against the live API. It returns the planned fields and `X-RateLimit-Remaining`, but no reset header. The details query was not repeated; `03-plan-reviewer.md` covers it.
- **Concept:** compared with sections 6.2, 8.1 and 9. The `Page { media }` correction, format mapping, status values and rate limit behavior are listed as concept changes.
- **Conventions:** feature folders, one type per file, no entity or migration, no UI text, no setting, no secret, and the search text is not logged.
- **Tests:** checked each named test against its behavior; each would fail without the change it covers. The two parallel calls, the window test, the slow attempt and the cancellation were checked by reasoning, not run.
- **Simplicity:** the deadline replaces the earlier separate limit per wait, and one limiter method serves the retry and the handler. No existing helper covers this.
- **Open questions:** none is open, and none was found that the plan decides silently.
- **Not run:** Docker is not available here (`docker info` fails), so `AniListApiTests` can only run in CI.

## Follow-up candidates

_None_ beyond the two items for #19 in `00-lead.md`.
