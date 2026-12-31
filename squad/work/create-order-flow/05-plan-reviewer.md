Role: plan-reviewer
Commit: c4e8258b96db1a449533345bc9626cc3e7816e85
Verdict: revise

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 7 | blocking | "`Features/Orders`: page", items "Submit" and `GetControls` | Two statements of the revised plan contradict each other: the submission always starts by setting `_isValidated`, and `_isValidated` is now part of `GetControls`. On the first tap on "Create order" with a complete form, the state of the controls therefore differs from the rendered one before `CollectionPage.SubmitAsync` is reached. It takes this for replaced controls and returns without sending anything and without a message. The button is then locked for one second, and only a further tap creates the order. This breaks the normal case, including the first criterion. | `CollectionPage.IsLocked` compares `GetControls()` with `_renderedControls`, and `SubmitAsync` returns if it is `true`. Reproduced with bUnit in a throwaway copy: a page derived from `CollectionPage` that sets the flag first sends 0 commands on the first tap and 1 on a second one after the lock; if it sets the flag only for an invalid input, the first tap sends 1. | Set `_isValidated` only if the draft is invalid, and say why, because the forms of the other pages set it first. That keeps the lock after the first invalid submission. Alternatively, derive the part of `GetControls` from the errors that are shown. `OrderWithVolumesOfThreeSeriesIsCreated` covers it if it submits exactly once on a form that was never submitted before; state this in the test. |

## Previous findings

| # | State | Reason |
|---|---|---|
| 1 | closed | `novalidate` on the new form, `BrowserDoesNotValidateForm`, and the untouched form in the Chromium check |
| 2 | closed | `IsLocked` for the button and in the handler of the page; two tests that count the remaining items |
| 3 | closed | No draft before the load, also for `GetControls`; `PageWaitsForCollection` renders first, with a selection and another time zone |
| 4 | closed | The draft item keeps series and edition; `SeriesDeletedInMeantimeBlocksOrder` |
| 5 | closed | The picker keeps the list and rebuilds it on `Store.Changed`; `PickerShowsVolumeAddedInMeantime` |
| 6 | closed | Accepted with reasons and checked in the Chromium run |

Finding 7 was introduced by the revision: `_isValidated` was added to `GetControls` for a gap the planner found.

## Maintainer questions

_None._ Finding 7 has a solution without a visible change to what the plan describes.

## Checked

- Coverage: read #26 through the API (no comments). Every scope item and criterion is mapped to a named test, and all five maintainer answers in `00-lead.md` are in the plan. What is out of scope is stated.
- Premise: read `CollectionPage`, `CommandDispatcher`, `SyncService`, `CollectionStore`, `CollectionCalendar`, the order pages and forms, `VolumeSelectionBar`, `VolumeTile`, `SeriesDetailPage`, `SeriesListPage`, `SeriesFilter`, and the rules for received volumes on both sides. They are as the plan describes, except for finding 7. #21 and #25 are closed.
- Premise, outcome: an acknowledged order stays visible in the store if the following pull fails, so the opened order page finds it. An abandoned one is removed, so `FindOrder` after a lost answer only finds a stored order.
- Premise, time zone: the store sets time zone and `IsLoaded` together before it raises `Changed`, so a draft created after the load has the right date.
- Concept: compared with sections 7.1 and 10. The planned changes cover the new behavior; the departure from the issue is maintainer answer 1.
- Conventions: reads from the store, one command through the dispatcher, no entity, migration, setting or dependency. All new keys are given in `en` and `de`.
- Tests: bUnit submits the form through a button with `form="..."`, so the page tests can tap the real button and respect its `disabled` state. No integration test is missing, because the behavior of the server stays the same.
- Existing tests: the disabled "Order selected" does not break the current selection tests of `SeriesDetailPageTests`; those that wait for the lock have at least one volume selected that is not received.
- Simplicity: no smaller solution found. The callback `OnChanged` is needed, because the page shows a text that depends on inputs in child components.
- Not checked: the behavior in a real browser (left to the Chromium run of the implementer), and the behavior of `/orders/new` after a reload.

## Follow-up candidates

_None._
