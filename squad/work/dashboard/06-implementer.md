Role: implementer
Commit: 6cc1a59ad3bc3f47532b48002f2f427482a65118
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Client.Tests/Features/Dashboard/DashboardOverviewTests.cs` | `EveryOverdueItemIsListed` uses fixed, ordered item IDs | Tests added and passing |

No production code changed.

## Deviations from the plan
_None._

## Tests
- Changed: `EveryOverdueItemIsListed`. The items are loaded in the reverse of the expected order, so the test also covers the item ID as the last sort key.
- Read the other tests in `DashboardOverviewTests` and `DashboardPageTests` for the same defect: none depends on the order of generated IDs. The sorting tests differ in date, series title or number; `VolumeOverdueInSeveralOrdersIsShownPerOrder` uses different expected dates; the remaining tests expect at most one entry per section.

## Checks run
- All tests in `Features.Dashboard` (42, including the repaired one), 50 separate runs with `dotnet test`: 0 runs failed. The review saw 15 of 25 such runs fail before the repair.
- `dotnet tool run reihitsu-format --check`: 0 of 417 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 772 passed, server 235 passed, 0 failed, 0 skipped. The integration tests did not run because Docker is not available.
- The layout check was not repeated, because nothing the browser loads has changed.

## Repairs
- #1 `fixed`: the IDs of both items are fixed instead of generated, so their order no longer depends on chance.

## Follow-up candidates
_None._
