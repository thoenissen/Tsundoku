Role: reviewer
Commit: 9cad9521d43dbc482b8a6bbb44f0580e7d80f54c
Verdict: findings

## Scope

Full review of `9cad952` against `origin/main` (`50a5217`). The checkout is the named head, and the diff is what `08-implementer.md` describes. The prompt carried no intended solution, cause or verdict.

One blocking finding: a missing test. The code it concerns behaves correctly. No bug was found.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 7 | blocking | `VolumeDetailPageTests`; `VolumeDetailPage.LeaveAfterDeletion` | No test covers a deletion that did not happen. The plan requires: "if `Store.FindVolume(Id)` is `null`, open `series/{seriesId}`; otherwise show the problem". With the condition `Volume != null` removed from `LeaveAfterDeletion`, all 448 client tests still pass. The page would then open the series after a rejected deletion or a lost connection, without telling the user that the volume still exists. | Add a test for a deletion that is unanswered and one that is rejected, both with the volume still stored: the page stays, the address is unchanged, and `Unconfirmed` or `NotSaved` is shown. For the unanswered one, "Try again" then deletes the volume and opens the series. A trial test of this kind passes on the current code and fails without the condition. |
| 8 | note | `CollectionPage.RunAsync`, `finally` | No test covers that the end of an earlier visit's request leaves the busy state of the current visit alone. With the check `visit == _visit` replaced by one that is always true, all client tests pass. Effect of such a regression: the controls of the volume shown now are enabled while its own request is still running. `SeriesDetailPage` had the same gap before the extraction. | Extend `OutcomeForOtherVolumeIsIgnored` or add a test in which the other volume has a running request when the first one is answered. |
| 9 | note | `VolumeDetailPage.GetControls` | No test covers that the presence of a cover is part of the controls. Without it, all client tests pass. The effect for the user is small, because "Remove cover" does not appear through a tap on a button. | Assert in `UploadedCoverIsAssigned` that "Remove cover" is locked right after the upload. |
| 10 | note | `VolumeDetailPageTests.CoverChosenBeforeOpeningOtherVolumeIsAssigned` (`await commandRequested`), also the awaits of `uploadRequested` | The awaits have no time limit. If the command is no longer sent after the visit has ended, which is the regression this test guards against, the run hangs instead of failing. Seen in a trial: no result until the run was stopped. In CI only the 30 minute limit of the job would end it, without naming the test. | Use `WaitAsync` with a time limit. |

## Previous findings

_N/A._ This is the first review of the change. Numbers continue after the plan reviews.

## Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 348 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test -c Release --filter "Category!=Integration"` | `Tsundoku.Client.Tests` 448 passed, `Tsundoku.Server.Tests` 230 passed, none failed or skipped |

Docker is not available, so the integration tests did not run in the repository. In a scratch copy with only `PostgreSqlFixture` changed, all of `Tsundoku.Server.Tests` without `ContainerImageTests` ran against a local PostgreSQL 16: 388 passed, 1 failed. The failure is `PostgreSqlContainerTests.ContainerExecutesQueries`, which needs Docker itself. CI has to confirm PostgreSQL 19 and `ContainerImageTests`.

Changes to the code in the scratch copy, to see whether the tests notice them:

| Change | Result |
|---|---|
| Server: no check whether the cover is stored | `UnknownCoverOfVolumeIsRejected` fails with `InternalServerError`, which confirms the reproduction of the maintainer comment |
| ISBN without check digit; other prefix | Noticed by the tests of `Isbn13`, validator and page |
| Upload: commands dropped after the visit, visit read after the upload, failure shown in another visit, empty selection not checked | Noticed |
| No lock; editor not part of the controls | Noticed |
| Edit based on the latest version; form closed after a duplicate ISBN; date of receipt in UTC | Noticed |
| The changes in findings 7, 8 and 9 | Not noticed |

Checked by reading:

- **Criteria:** invalid ISBNs are refused by the form and by the validator the server uses; every change goes through `CommandDispatcher`; all 24 new keys exist in `en` and `de` and are used.
- **Deviations:** the five in `08-implementer.md` are internal and justified. `SeriesDetailPageTests` is unmodified.
- **Conventions and documentation:** no model change, no setting, no `TODO` or issue number in source. The concept and `docs/architecture.md` agree with the code.

Not checked: the page in a real browser, including layout, leaving the page during an upload and cancelling the file chooser.

## Follow-up candidates

_None._ beyond the one in `06-planner.md`.
