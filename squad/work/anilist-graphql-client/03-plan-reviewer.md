Role: plan-reviewer
Commit: f4edc59c4c7451c662524bbec5efa0d69e8612ea
Verdict: revise

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Approach: Pipeline, Failures, Endpoint; Concept and documentation; Tests | A persistent rate limit with an indicated delay of 30 to 60 s ends in `502` without `Retry-After`, not in the `503` with `Retry-After` that the endpoint table and the planned concept text promise. The 90 s total timeout expires during a later wait, the last 429 is lost, and the client only sees `TimeoutRejectedException`, for which the plan names no `RetryAfter`. This includes the plan's own default of 60 s for a 429 without the header. A wait in `AniListRateLimitHandler` that the total timeout cuts off ends the same way by the plan's description. No named test covers it: `LongDelayIsNotRetried` uses 300 s, and `RateLimitIsReported` does not state its delay. | Trial with package 11.1.0, the plan's total timeout, retry options and attempt timeout, a `FakeTimeProvider`, and a server that always answers 429 (rate limit handler left out). `Retry-After` 60, 40 and 30: `TimeoutRejectedException` after 90 s, with 2, 3 and 3 requests. `Retry-After` 20: the 429 is returned after 60 s and 4 requests. | Make every failure caused by the rate limit carry its remaining delay, for example by not starting a wait that does not fit into the remaining total time, or by taking the remaining block from the limiter when the total timeout expires. Add a resilience test with a persistent 429 of 60 s that expects `AniListException` with `RetryAfter`. |
| 2 | note | Tests: `ExhaustedLimitDelaysNextRequest` | The test does not prove the stated rule "60 s after the first response of the current window". The exhausting response is also the first one, so an implementation that always blocks 60 s from the exhausting response passes. | Test description compared with the rate limiter section | Send a first response with quota left, advance the clock, then exhaust the limit and expect only the rest of the window. |
| 3 | note | Tests: `AniListResilienceTests` | Three stated behaviors have no test: an attempt over 10 s is retried, a network failure becomes `AniListException`, and cancellation by the caller passes through. The last two depend on telling two kinds of `TaskCanceledException` apart. | Failures paragraph compared with the test list | Add short tests, at least for cancellation by the caller. |
| 4 | note | Notes; Concept and documentation | A search can take up to 90 s and a reverse proxy may end it earlier, but only the handover says so, and `squad/work/` is deleted before the pull request. | Notes, "A rate-limited search can take up to 90 s"; `squad/README.md`, "Handovers are files" | Put one sentence into the planned section of `docs/architecture.md` or into `docs/operations.md`. |
| 5 | note | Approach: Queries; Concept and documentation | The search returns at most 20 entries and the endpoint offers no paging. The planned concept text does not mention the limit, so #19 cannot learn it there. | `Page(page: 1, perPage: 20)` | Name the limit in the search bullet of section 8.1. |
| 6 | note | Notes | Adult titles can appear in the results. This follows the query in the issue and the concept, so the plan decides nothing against them, but the maintainer may not expect it. | `docs/concept.md:250` has no adult filter; the presence of such results is the planner's finding, not repeated here | The lead can mention it with the follow-up candidates, for #19. |

## Previous findings

_N/A._

## Maintainer questions

_None._

## Checked

- **Coverage:** every scope item and criterion of #16 maps to a file and a named test. Leaving media details without an endpoint matches the issue, which lists only the search endpoint. The retry criterion itself is covered for seconds and HTTP date; finding 1 concerns the outcome when the limit persists.
- **Premise:** read `Program.cs`, `ApiExtensions.cs`, `SetupExtensions.cs`, `DatabaseServiceCollectionExtensions.cs`, `SetupError.cs`, `AccountService.cs`, `SecurityHeadersMiddleware.cs`, `FakeOidcProvider.cs`, `BrowserSignIn.cs` and `TsundokuApplicationFactory.cs`; the plan's statements about them hold. `WithWebHostBuilder` with `ConfigureTestServices` is already used in `SystemSettingsServiceTests.cs`. #10 is closed, and #16 has no comments.
- **AniList:** ran both queries against the live API. The details query returns a manga (30002) and answers 404 with `data.Media: null` for an anime ID (1), so repeating `format_in` works as described. The search with `SEARCH_MATCH` works. Successful responses carry `X-RateLimit-Limit: 30` and `X-RateLimit-Remaining`, and no reset header. No real 429 was provoked.
- **Pipeline:** the trial for finding 1 also confirms that a persistent 500 leads to four requests and that the timeout strategies record no positive due time, so the test technique is usable.
- **Concept:** compared with sections 6.2, 8.1 and 9. The `Page { media }` correction, the format mapping and the status values are listed as concept changes.
- **Conventions:** feature folders, one type per file, no required environment variable, no entity or migration, no UI text, no secret. The new package is approved in `00-lead.md`.
- **Tests:** checked each named test against its criterion; gaps are findings 1 to 3. Docker is not available here (`docker info` fails), so `AniListApiTests` can only run in CI.
- **Simplicity:** the limiter's state and its handler are separate for a stated and valid reason (`IHttpClientFactory` recreates handlers). No existing helper covers this, and caching is left out.
- **Open questions:** none is open, and none was found that the plan decides silently.
- **Not checked:** the planner's claim that the solution builds with the package without warnings was not repeated.

## Follow-up candidates

_None_ beyond the Content Security Policy item for #19 in `02-planner.md`; `img-src 'self' data: blob:` is confirmed in `SecurityHeadersMiddleware.cs`.
