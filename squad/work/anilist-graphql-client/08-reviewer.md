Role: reviewer
Commit: 089503afde2164817c19ff3310e13ac1d42d614e
Verdict: findings

The run has one issue, so the sections below are those of #16.

## Scope

Full review of `089503a` against `origin/main` (`016ffeb`, also the merge base). The checkout and the diff match `06-implementer.md` and `07-implementer.md`.

No bug was found in the production code. The one blocking finding is a missing test.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `AniListResilienceTests.ExhaustedLimitDelaysNextRequestUntilWindowEnds`; `AniListRateLimiter.Update`, restart of `_windowStart` | No test covers a rate limit window after the first one. With the condition reduced to `_windowStart == null`, all AniList tests still pass. The server would then ignore `X-RateLimit-Remaining: 0` from one minute after its first request until it restarts, because the computed end of the block lies in the past. The code itself is correct: a trial test for the second window passed with it and failed with the changed condition. | Add a test: a first response, 100 s later a second one that starts a new window, 20 s later one with `X-RateLimit-Remaining: 0`. The next search has to wait 40 s. |
| 2 | note | `AniListEndpoints.SearchAsync`, `Math.Ceiling` | The plan has `Retry-After` rounded up, but no test proves it: with `Math.Floor` all AniList tests still pass. Fractions are normal here, because the 429 of `AniListRateLimitHandler` carries the remaining time. | Test a second search while the first limit is still active, with a controlled clock and a fractional remaining time. |
| 3 | note | `AniListClient.SearchAsync`, `media.OfType<AniListMedia>()` | Skipping `null` entries is a listed deviation without a test. With an exception instead of the skip, all AniList tests still pass. | Add a `null` entry to a stubbed result and assert that the other entries are returned. |

Finding 1 blocks because `X-RateLimit-Remaining` is in the scope of #16 and a running server is past its first window almost all the time. Findings 2 and 3 are details with a small effect.

## Previous findings

_N/A._

## Checks run

On `089503a`:

- `dotnet tool run reihitsu-format --check`: 0 of 199 files need formatting, exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 83 passed, server 132 passed, none failed or skipped.
- **Not run:** all tests with `Category=Integration`, including `AniListApiTests`, because Docker is not available (`docker info` fails). They were only read here. `07-implementer.md` reports a substitute run against PostgreSQL 16, which was not repeated. CI has to confirm them with PostgreSQL 19.

In a clone outside the repository:

- The AniList tests without Docker passed in 3 of 3 further runs.
- Mutations the tests detect:
  - the window restarts with every response: `ExhaustedLimitDelaysNextRequestUntilWindowEnds` fails;
  - `CanWait` does not reserve time for the attempt: `PersistentRateLimitIsReported` with 30 s fails;
  - a 429 does not block other requests: `LongDelayIsNotRetried` and `TooManyRequestsBlocksOtherRequests` fail.
- Mutations the tests do not detect: those of findings 1 to 3.
- Trial on the real clock: five parallel searches, the first request answered with `Retry-After: 2`. All five returned their results within 1.9 to 3.5 s.

Live AniList API, with `curl`: the details document returned the expected fields for a known ID, and 404 with `data.Media: null` for an unknown one. This closes the gap named in `06-implementer.md`. The C# client was not run against the live API.

By reading:

- **Criteria:** both functional criteria hold and have tests that assert them.
- **Plan:** every deviation found is listed by the implementer and justified. Notes #7 and #8 of `05-plan-reviewer.md` are applied.
- **Security:** the endpoint inherits the authorization of the API group. The search text only travels in the GraphQL variables and is not in the client's log messages.
- **Enums:** the JSON attribute on `SeriesType` and `PublicationStatus` does not affect the database, which stores them through `HasConversion<string>()`.
- **Documents:** the concept, `docs/architecture.md` and `docs/operations.md` agree with the code.
- **Hygiene:** no change outside the scope, no `TODO`, and no issue number in source.

## Follow-up candidates

_None_ beyond those in `00-lead.md`.
