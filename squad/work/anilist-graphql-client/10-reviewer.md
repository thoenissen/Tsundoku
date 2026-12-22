Role: reviewer
Commit: 87c67466339d6f5154711b2caaea9ceed1bfc1d5
Verdict: pass

The run has one issue, so the sections below are those of #16.

## Scope

Repair delta of `87c6746` against `089503a`; base is `origin/main` (`016ffeb`). The checkout and the diff match `09-implementer.md`: outside `squad/work/` only three test files changed, and no test was removed or weakened. The repair did not grow beyond its findings. The production code of the change was read again as the context of the new tests, without a new finding.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings

- #1 (blocking): closed. `ExhaustedLimitInLaterWindowDelaysNextRequestUntilThatWindowEnds` covers a later window.
- #2 (note): closed. `RemainingRateLimitIsRoundedUp` proves the rounding.
- #3 (note): closed. `SearchSkipsEmptyEntries` proves that `null` entries are skipped.

`AniListEndpointsTests` now runs on a `FakeTimeProvider`. This does not weaken its existing tests: none of them waits for the clock.

## Checks run

On `87c6746`:

- `dotnet tool run reihitsu-format --check`: 0 of 199 files need formatting, exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 83 passed, server 135 passed, none failed or skipped.
- **Not run:** all tests with `Category=Integration`, including `AniListApiTests`, because Docker is not available (`docker info` fails). CI has to confirm them.

In a new clone outside the repository, with the AniList tests that need no Docker (42 tests):

- Unchanged code: passed in 3 of 3 runs.
- Each mutation was applied alone:

| Mutation | Failing tests |
|---|---|
| `AniListRateLimiter.Update`: condition reduced to `_windowStart == null` | `ExhaustedLimitInLaterWindowDelaysNextRequestUntilThatWindowEnds` |
| `AniListRateLimiter.Update`: the window restarts with every response | `ExhaustedLimitInLaterWindowDelaysNextRequestUntilThatWindowEnds`, `ExhaustedLimitDelaysNextRequestUntilWindowEnds` |
| `AniListEndpoints.SearchAsync`: `Math.Floor` instead of `Math.Ceiling` | `RemainingRateLimitIsRoundedUp` |
| `AniListEndpoints.SearchAsync`: `Math.Round` instead of `Math.Ceiling` | `RemainingRateLimitIsRoundedUp` |
| `AniListClient.SearchAsync`: exception instead of skipping a `null` entry | `SearchSkipsEmptyEntries` |

## Follow-up candidates

_None_ beyond those in `00-lead.md`.
