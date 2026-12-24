Role: reviewer
Commit: ccf1a139b287265b85eb751007ebe43dfca5f2c7
Verdict: pass

## Scope

Repair delta of `ccf1a13` against `9cad952`; base `origin/main` is `50a5217`. The checkout is the named head. Outside `squad/`, the repair changes only `VolumeDetailPageTests.cs` (117 lines added, 5 removed), as `10-implementer.md` describes. It did not grow beyond findings 7 to 10. The prompt carried no intended solution, cause or verdict.

Reviewed in full: the repair, the test helpers it uses, `CollectionPage` and `VolumeDetailPage`. The rest of the change was reviewed in `09-reviewer.md` and is unchanged; it was not reviewed in full again.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings

Each regression was made again in a scratch copy of the head, one at a time, and all client tests ran. Without a regression, all 451 pass there.

| # | State | Regression | Tests that fail |
|---|---|---|---|
| #7 | closed | `LeaveAfterDeletion` without `Volume != null` | `UnansweredDeletionOfStoredVolumeIsRepeated`, `RejectedDeletionIsReported` |
| #8 | closed | Check of the visit in the `finally` of `RunAsync` always true | `EndOfRequestForOtherVolumeKeepsChangesBlocked` |
| #9 | closed | `GetControls` without the cover | `UploadedCoverIsAssigned` |
| #10 | closed | Prepared command not sent after the visit has ended | `CoverChosenBeforeOpeningOtherVolumeIsAssigned` after 30 seconds, no hang; `CoverChosenBeforeLeavingIsAssigned`; the `Created` case of `FailedCoverForOtherVolumeIsIgnored` |

No await of `uploadRequested` or `commandRequested` without a time limit is left. No existing assertion was removed or weakened.

## Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 348 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test -c Release --no-build --filter "Category!=Integration"`, directly after that build | `Tsundoku.Client.Tests` 451 passed, `Tsundoku.Server.Tests` 230 passed, none failed or skipped |
| `VolumeDetailPageTests` and `SeriesDetailPageTests` 10 times in a row while all processor cores were kept busy | 100 passed each time |

The integration tests did not run in this review, because Docker is not available. The run against PostgreSQL 16 in `09-reviewer.md` still covers the server code, which is unchanged since then. CI has to confirm PostgreSQL 19 and `ContainerImageTests`.

Not checked: the page in a real browser, including layout, leaving the page during an upload and cancelling the file chooser.

## Follow-up candidates

_None._ beyond the one in `06-planner.md`.
