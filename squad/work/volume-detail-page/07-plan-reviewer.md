Role: plan-reviewer
Commit: d44245fc3d689e33c68444104d57c260e0bff79f
Verdict: approve

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 6 | note | Tests, `CancelledFileChooserChangesNothing` ("the markup is unchanged") | Comparing the `Markup` strings fails although nothing visible has changed. Blazor renders the page again after every event, and a button with a lambda as handler gets a new event ID (`blazor:onclick="1"` becomes `"3"`). The status buttons are such buttons. | Trial in a scratch copy, bUnit 2.15.2: `Assert.Equal(before, cut.Markup)` fails on `blazor:onclick`, `cut.MarkupMatches(before)` passes. | Compare with `MarkupMatches`. The implementer can do this without a new revision of the plan. |

## Previous findings

- #1 (blocking): `closed`, unchanged since `05-plan-reviewer.md`.
- #2 (note): `closed`, unchanged.
- #3 (note): `closed`, unchanged.
- #4 (blocking): `closed`. The handler returns on `FileCount == 0` before it reads `File` or starts anything, and `CancelledFileChooserChangesNothing` proves it. In the trial the same event without the check ends with `InvalidOperationException: No file was supplied.`, so the test fails without the check. With the check nothing changes, and a file chosen afterwards is handled.
- #5 (note): `closed`. It needed no change to the plan; `00-lead.md` names it for `Review notes` of the pull request.

## Maintainer questions

_None._ Both earlier questions are answered in `00-lead.md`, and the plan follows the answers.

## Checked

The only code run was a small component with the described handler, in a scratch copy of the repository. The plan itself is not built, nothing in the repository was changed, and the integration tests cannot run here.

- **Difference to the previous plan:** compared `04-planner.md` and `06-planner.md`. Only finding 4 and its documentation changed; the statement "Everything else is unchanged" holds.
- **Coverage:** every criterion of #22, the maintainer comment and both maintainer answers have a named test. Order history, read state and scan are out of scope in the issue as well.
- **Premise, client:** read `SeriesDetailPage`, `CommandDispatcher`, `SyncService`, `CollectionStore`, `CommandProjection`, `VolumeSelectionBar` and `VolumeTile`; they are as described. A command is sent regardless of the visit today, and a pending deletion hides the volume at once.
- **Premise, server:** read `VolumeCommandHandler`, `SeriesCommandHandler.CreateAsync`, `SyncCommandExecutor`, `CoverEndpoints` and `CoverExtensions`. The lock is taken before the handler runs, and the upload answers with the statuses the plan maps. The `400` for an ID that is not UUID v7 cannot occur with the planned ID.
- **Premise, refactoring:** `SeriesDetailPageTests` uses `.selection-bar` but not `.selection-bar__statuses`, so moving that class does not contradict "unmodified".
- **Premise, ISBN:** calculated the check digits. All valid ISBNs in the existing tests and in the plan are valid under the new rule, and `4006381333931` is a valid EAN without the ISBN prefix.
- **Dependencies:** `gh api` reports #21 as closed; #27, #34, #39, #74, #75 and #78 are open.
- **Concept:** read 7.1 and 8.4 and the parts of 6.2, 9 and 10 on covers, commands, conflicts and the pages. The plan agrees, and the new behavior is among its concept changes.
- **Conventions:** changes go through `CommandDispatcher`. `DataAccessConventionTests` searches base types and does not forbid `CoverClient`. No model change, no migration, no setting.
- **Localization:** every new key has `en` and `de` text; none of them exists yet, and the reused texts fit.
- **Tests:** the completeness tests for validation, serialization and projection run over `CreateCommandsOfEveryType`, so the new command is covered there. The remaining tests assert requests, commands or visible results.
- **Simplicity:** no smaller solution found that keeps the maintainer's answers and avoids a second copy of the retry and lock logic.

## Follow-up candidates

_None._ beyond the one in `06-planner.md`.
