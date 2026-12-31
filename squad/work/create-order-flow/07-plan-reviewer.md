Role: plan-reviewer
Commit: 92f1933a7dff3c3b2dd8ccc201ec2e08ee047b8d
Verdict: approve

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|

_None._

## Previous findings

| # | State | Reason |
|---|---|---|
| 1 | closed | `novalidate` on `create-order-form`, `BrowserDoesNotValidateForm`, and the untouched form in the Chromium run |
| 2 | closed | `IsLocked` disables "Remove" and is checked in the handler of the page; `DoubleTapOnRemoveRemovesOneItem`, `DoubleTapThatOpensPageChangesNothing` |
| 3 | closed | No draft before the load, also for `GetControls`; `PageWaitsForCollection` |
| 4 | closed | The draft item keeps series and edition; `SeriesDeletedInMeantimeBlocksOrder` |
| 5 | closed | The picker rebuilds its list on `Store.Changed`; `PickerShowsVolumeAddedInMeantime` |
| 6 | closed | Accepted with reasons and checked in the Chromium run |
| 7 | closed | `_isValidated` is set only for an invalid draft, and nothing in `GetControls` changes before `SubmitAsync`. Confirmed with a throwaway bUnit page, see "Checked". `OrderWithVolumesOfThreeSeriesIsCreated` taps once on a form that was never submitted and fails with the former order of the steps. |

## Maintainer questions

_None._

## Checked

- Coverage: read #26 through the API (no comments). Every scope item and criterion maps to a named test, and all five maintainer answers in `00-lead.md` are in the plan. What is out of scope is stated.
- Change of the revision: compared `04-planner.md` with `06-planner.md`. Only the submission, the tests belonging to it, one item of the Chromium run and the revision notes changed.
- Premise, submission: read `CollectionPage` and ran a page derived from it, outside the repository, with the planned order of the steps against `CollectionServerStub`. One tap on a complete form sends 1 request. After an invalid submission (nothing sent, locked at once), a correction and the end of the lock, one tap sends 1. After a rejection and the end of the lock, one tap sends a second one. Invalid submission followed by a rejection behaves the same. All 4 cases passed.
- Premise, rest: read `CommandDispatcher`, `SyncService`, `CollectionStore`, `CollectionCalendar`, the order page, its forms and inputs, `VolumeSelectionBar`, `VolumeTile`, `SeriesDetailPage`, `SeriesFilter`, the validator, and the check for received volumes on both sides. They are as the plan describes. Abandoned commands are removed also if the pull fails, so `FindOrder` after a lost answer finds only a stored order. #21 and #25 are closed.
- Concept: compared with sections 7.1 and 10. The planned changes to section 10 cover the new behavior; the departure from the issue is maintainer answer 1. 7.1 needs no change.
- Conventions: feature folders, reads from the store, one command through the dispatcher; no entity, migration, setting or dependency. All new keys are given in `en` and `de`.
- Tests: the named tests assert their criterion, and those for the lock fail without it. No integration test is missing, because the behavior of the server stays the same and `OrderCommandApiTests.OrderingSetsVolumesToOrdered` covers it.
- Simplicity: no smaller solution found that keeps the maintainer answers; existing components, classes and texts are reused.
- Not checked: the behavior in a real browser, which the plan leaves to the Chromium run of the implementer, and the two statements about Chromium in the plan's notes. The full build and test suite was not run, because the plan changes no code.

## Follow-up candidates

_None._
