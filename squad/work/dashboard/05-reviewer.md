Role: reviewer
Commit: 64f6642bf544449850ce4e026eea6cbc414c33a7
Verdict: findings

## Scope
Full review. Head `64f6642bf544449850ce4e026eea6cbc414c33a7`, base `origin/main` `9c9aeba4d2267997701aeaddd82ba65ae184b767`. The diff is what `04-implementer.md` describes; after its commit `802ccd6` only handovers changed.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `tests/Tsundoku.Client.Tests/Features/Dashboard/DashboardOverviewTests.cs`, `EveryOverdueItemIsListed` (assertion in line 239) | The test is unstable: it failed in 25 of 50 runs of the unchanged build. Both items have the same expected date and the same volume, so only the last sort key, the item ID, decides their order. The test expects the item created first to come first, but `SyncTestData.CreateOrderItem` uses `Guid.CreateVersion7()`, whose IDs are in random order within one millisecond. In the inspected failure, both IDs start with `01a2ccdf-4cb8` and the second item has the smaller one. The production code is right; the test would make CI fail at random. | Give the two items fixed, ordered IDs through the `id` parameter of `SyncTestData.CreateOrderItem`, which also proves the last sort key, or give them different expected dates. Run the test repeatedly afterwards; one passing run proves nothing here. |

## Previous findings
_N/A._

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 417 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`, one run: client 772 passed, server 235 passed, 0 failed, 0 skipped. This run passed only by chance, see finding 1.
- `EveryOverdueItemIsListed` alone, 25 runs: 10 failed. All tests in `Features.Dashboard` (42), 25 runs: 15 failed, each time only this test. The other 41 passed in all 25 runs.
- The integration tests did not run, because Docker is not available.
- Layout: read `check.js` and looked at the four contact sheets and at `dashboard-filled-320-de-end.png`, `dashboard-filled-390-de.png` and `dashboard-filled-1280-de.png` in full size (`sheet-390.png` and `sheet-1280.png` lack the top of the filled German page). Nothing in the content is cut off, overlapping or covered by the navigation, in both languages. The script was not run again; its measurements are taken from `04-implementer.md`.

By reading, without a finding: acceptance criteria, both maintainer answers, the rules against sections 7.1 and 8.6 of the concept, the additions to the concept, access to the store only, the moved volume title and its use in `OrderItemEntry`, texts in `en` and `de`, list keys, and the three notes of the plan review. The deviations from the plan are listed in `04-implementer.md` and do not weaken a test.

## Follow-up candidates
- Confirmed on the screenshots, already in `00-lead.md`: at a width of 320 px the German labels "Bestellungen" and "Einstellungen" of the bottom navigation are cut off (`.app-nav__item` in `src/Tsundoku.Client/wwwroot/css/app.css`).
