Role: implementer
Commit: 14e1999277ea5f7f5bfbd8dc3a314a558f8a294a
Verdict: done

Repair round 1, for the findings of `05-reviewer.md`. Only tests changed.

## Changes

| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesOverviewTests.cs` | Titles of `SeriesAreSortedByTitle` | Tests |
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesFilterTests.cs` | New case and summary of `TextIsFoundInEveryTitle` | Tests |

## Deviations from the plan

- `SeriesAreSortedByTitle` uses `B`, `a`, `c` instead of the planned `b`, `A`, `c`, because of finding 1.

## Tests

Each test was run against production code changed temporarily, which was restored afterwards:

| Temporary change | Result of the client tests |
|---|---|
| `StringComparer.Ordinal` in `SeriesOverview.Create` | Only `SeriesAreSortedByTitle` fails (1 of 274) |
| `CompareOptions.IgnoreWidth` removed from `SeriesFilter` | Only `TextIsFoundInEveryTitle` with `ＦＲＩＥＲＥＮ` fails (1 of 274) |

## Checks run

- `dotnet tool run reihitsu-format --force -- <the two test files>`: 0 of 2 files changed; `--check`: 0 of 312 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 274 passed, server 230 passed, none failed or skipped.
- Integration tests did not run: Docker is not available.
- The layout check was not repeated, because no production code changed.

## Repairs

| Finding | Status | How |
|---|---|---|
| 1 (blocking) | fixed | The titles are `B`, `a`, `c`, expected as `a`, `B`, `c`; an ordinal sort gives another order |
| 2 (note) | fixed | Case with the full-width text `ＦＲＩＥＲＥＮ` added; the summary now names the width |

## Follow-up candidates

_None_ beyond the one in `02-planner.md`.
