Role: implementer
Commit: 44291eb6599934cce6402c1a992984633a7f89d4
Verdict: done

## Changes

| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Client.Tests/Features/Volumes/VolumeDetailPageTests.cs` | Three new tests, one extended test, time limit for waiting for a request | Findings 7 to 10 of `09-reviewer.md` |

Tests only. Production code, resources and documentation are unchanged since `08-implementer.md`.

## Deviations from the plan

_None._

The prompt carried no intended solution, cause or verdict.

## Tests

- New: `UnansweredDeletionOfStoredVolumeIsRepeated`, `RejectedDeletionIsReported`, `EndOfRequestForOtherVolumeKeepsChangesBlocked`.
- Extended: `UploadedCoverIsAssigned`.
- The production code already behaved correctly, so the tests pass on it. To show that they guard the behavior, each regression named in the review was made in a scratch copy, one at a time:

| Regression | Tests that fail |
|---|---|
| 7: `LeaveAfterDeletion` without `Volume != null` | `UnansweredDeletionOfStoredVolumeIsRepeated`, `RejectedDeletionIsReported` |
| 8: check of the visit in `RunAsync` always true | `EndOfRequestForOtherVolumeKeepsChangesBlocked` |
| 9: `GetControls` without the cover | `UploadedCoverIsAssigned` |
| 10: command not sent after the visit has ended | `CoverChosenBeforeOpeningOtherVolumeIsAssigned` after 30 seconds instead of hanging; also `CoverChosenBeforeLeavingIsAssigned` and one case of `FailedCoverForOtherVolumeIsIgnored` |

## Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | 0 of 348 files need formatting |
| `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test -c Release --filter "Category!=Integration"` | `Tsundoku.Client.Tests` 451 passed, `Tsundoku.Server.Tests` 230 passed |
| Client tests 10 more times in a row, because some depend on delayed answers | 451 passed each time |

The integration tests did not run, because Docker is not available. CI runs them.

## Repairs

| # | Result | How |
|---|---|---|
| 7 | fixed | One test per case. In both, the page stays, the volume is still shown and the address is unchanged. The unanswered deletion shows `Unconfirmed`, and "Try again" sends the same command and opens the series. The rejected one shows `NotSaved`. |
| 8 | fixed | New test: a status change of the first volume is answered while the other volume uploads a cover. The controls stay disabled until the upload ends. The second request is an upload, because `SyncService` sends commands one after another, so a second command would not be running yet. |
| 9 | fixed | `UploadedCoverIsAssigned` asserts that "Remove cover" is locked right after the upload and unlocked after the lock. |
| 10 | fixed | All five awaits of `uploadRequested` and `commandRequested` go through `WaitForRequestAsync`, which fails after 30 seconds. The new test uses it as well. |

## Follow-up candidates

_None._ beyond the one in `06-planner.md`.
