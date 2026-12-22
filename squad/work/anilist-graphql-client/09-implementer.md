Role: implementer
Commit: 4897d25eee932fadce2804087745f85d762cd8c3
Verdict: done

The run has one issue, so the sections below are those of #16. This handover covers the first repair round (`08-reviewer.md`). Only tests changed; no production code or documentation did.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Server.Tests/Features/AniList/AniListResilienceTests.cs` | New test for finding 1 | Tests |
| `tests/Tsundoku.Server.Tests/Features/AniList/AniListEndpointsTests.cs` | New test for finding 2; the application of this test class now runs on a `FakeTimeProvider` | Tests |
| `tests/Tsundoku.Server.Tests/Features/AniList/AniListClientTests.cs` | New test for finding 3 | Tests |

## Deviations from the plan

_None._

## Tests

Three new tests. They pass with the unchanged production code, so each was checked against a mutation in a new clone of the commit above, outside the repository. In every case only the named test failed:

| Mutation | Failing test |
|---|---|
| `AniListRateLimiter.Update`: condition reduced to `_windowStart == null` | `ExhaustedLimitInLaterWindowDelaysNextRequestUntilThatWindowEnds` |
| `AniListEndpoints.SearchAsync`: `Math.Floor` instead of `Math.Ceiling` | `RemainingRateLimitIsRoundedUp` |
| `AniListEndpoints.SearchAsync`: `Math.Round` instead of `Math.Ceiling` | `RemainingRateLimitIsRoundedUp` |
| `AniListClient.SearchAsync`: exception instead of skipping a `null` entry | `SearchSkipsEmptyEntries` |

Without a mutation, the AniList tests without Docker passed in 3 of 3 runs in that clone.

## Checks run

- `dotnet tool run reihitsu-format --force -- tests/Tsundoku.Server.Tests/Features/AniList`: 0 files changed. `dotnet tool run reihitsu-format --check`: exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 83 passed, server 135 passed, none failed or skipped.
- **Not run:** all tests with `Category=Integration`, including `AniListApiTests`, because Docker is not available (`docker info` fails). The substitute run against a local PostgreSQL from `07-implementer.md` was not repeated.

## Repairs

- **#1 (blocking): fixed.** `ExhaustedLimitInLaterWindowDelaysNextRequestUntilThatWindowEnds` sends a first response, a second one 100 s later and one with `X-RateLimit-Remaining: 0` another 20 s later. The next search waits 40 s, and is not sent after 39 s.
- **#2 (note): fixed.** `RemainingRateLimitIsRoundedUp` searches again 10.7 s into a limit of 300 s. The remaining 289.3 s are reported as `Retry-After: 290`, without a second request to AniList.
- **#3 (note): fixed.** `SearchSkipsEmptyEntries` returns a `null` between two entries and expects both of them.

## Follow-up candidates

_None_ beyond those in `00-lead.md`.
