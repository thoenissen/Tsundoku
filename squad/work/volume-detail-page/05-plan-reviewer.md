Role: plan-reviewer
Commit: 1b23cf0491a3397d2fc3242738fa40db9bcd71d1
Verdict: revise

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 4 | blocking | Approach, `VolumeDetailPage`, cover section ("Choosing a file saves it at once"); Tests | The plan assumes that every event of `InputFile` carries a file. Blazor also raises `OnChange` when the user opens the file chooser and cancels it, with an empty list. Reading `File` then throws, so an ordinary cancellation shows the bar "An unexpected error has occurred". No planned test covers it, so the implementation can pass all tests with this error. It was already missing in `02-planner.md`; the first review did not see it. | `blazor.webassembly.js` 11.0.1 (the pinned version): `addEventListener("cancel", ...)` calls `NotifyChange` with `[]`. Trial in a copy of the repository: `OnChange` with `new InputFileChangeEventArgs([])` and a handler reading `File` ends with `InvalidOperationException: No file was supplied.` The app has no `ErrorBoundary`; `wwwroot/js/app.js` holds the text of the bar. | State that an empty selection changes nothing: no request, no busy state, and a shown problem stays. Check it before `PrepareAndSubmitAsync`. Add a test that raises `OnChange` with an empty list and expects no exception, no request and an unchanged page. |
| 5 | note | Notes ("After the user has left the page ... are not reported") | A failed upload is lost silently once the user has left the page. This matches how every change behaves today, but an upload takes seconds instead of a moment, so users will meet it more often. The plan states it openly, so it is no finding against the plan. | `OutcomeForOtherSeriesIsIgnored`; `Notes` and `Out of scope` of the plan. | Nothing to change in the plan. The lead can name it under `Review notes` of the pull request as a decision the maintainer could overrule. |

## Previous findings

- #1 (blocking): `closed`. `PrepareAndSubmitAsync` dispatches after the preparation whether or not the visit has ended, the command is built from the captured volume, and the captured visit decides about everything that touches the page. `CoverChosenBeforeLeavingIsAssigned` and `CoverChosenBeforeOpeningOtherVolumeIsAssigned` would fail with the behavior of the previous plan.
- #2 (note): `closed`. `RecordedRequest.Content` and `ContentType` and `RespondToPrefixAsync` make the assertions possible.
- #3 (note): `closed`. `DateOfReceiptIsShownInLocalTime` uses a time zone in which the date differs.

## Maintainer questions

_None._

## Checked

Nothing in the repository was built or changed. The trials ran in a scratch copy of it. Docker is not available here.

- **Difference to the previous plan:** compared `02-planner.md` and `04-planner.md` line by line. The changes concern only the three findings and their documentation; the statement "everything else is unchanged" holds.
- **Coverage:** every criterion of #22 and the maintainer comment has a named test. The gap is finding 4.
- **Premise, pending upload:** ran a trial with bUnit 2.15.2. `UploadFiles` in `Task.Run` with a delayed answer allows disposing the component, and also showing another ID and clicking a button, while the upload is pending. The handler then runs to its end and sends its second request in both cases.
- **Premise, input element:** `readFileData` in `blazor.webassembly.js` looks up the file through the element once and returns the blob, so the element is needed only to open the stream, as the plan says. The same script clears the value on every click, so the same file can be chosen again after a failed upload. Not tried in a browser.
- **Premise, retry and lock:** `SeriesDetailPage` sends regardless of `_visit` and only ignores the outcome. `SyncService` runs requests in order and does not depend on the page, so a command sent after the page was left still reaches the store.
- **Premise, server:** `VolumeCommandHandler`, the cover check in `SeriesCommandHandler`, the statuses of `PUT /api/covers/{id}` and the limit in `CoverExtensions` are as described. The named existing tests exist.
- **Dependencies:** `gh api` reports #21 as closed; #27, #34, #39, #74, #75 and #78 are open.
- **Concept:** read 6.1, 6.2, 7.1, 8.4, 9 and 10. The rule that the last command wins, which the plan applies to two covers chosen in a row, matches section 9. The planned concept changes cover the new behavior.
- **Conventions:** changes go through `CommandDispatcher`. `DataAccessConventionTests` also searches base types, so `CollectionPage` is covered, and `CoverClient` is not a forbidden service. No model change, no new setting.
- **Localization:** no new key compared with `02-planner.md`; every new key has `en` and `de` text. An empty selection needs no text.
- **Tests:** a trial confirmed that `FakeTimeProvider` with a custom zone of UTC+2 turns 2026-03-14T23:30Z into March 15. The stub of the collection applies commands with `CommandProjection`, so the store can show the assigned cover as the tests expect. Finding 4 is the missing test.
- **Simplicity:** the second method on `CollectionPage` has only one user, but it needs the private state for visits, busy and retry there. The extension of the stub is as small as the tests allow.

## Follow-up candidates

_None._ beyond the one in `04-planner.md`.
