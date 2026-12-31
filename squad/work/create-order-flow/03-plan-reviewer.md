Role: plan-reviewer
Commit: a0f311e
Verdict: revise

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | "`Features/Orders`: page", item "Submit"; test `InvalidInputIsNotSent` | The plan says that submitting an invalid draft sets `_isValidated`, shows the errors at the fields and shows `CreateOrder.InputInvalid` in the bar. In a browser this does not happen while the shop or the order date is blank. Both inputs are `required` (moved from `OrderForm`), and the form does not turn off the validation of the browser, so no `submit` event is raised. The user only sees the message of the browser, in the language of the browser. An untouched form (shop blank, no volume) therefore never shows `VolumesMissing` or the bar on the first tap. The cases "shop missing" and "date missing" of `InvalidInputIsNotSent` still pass, because bUnit does not run this validation: they prove a state the browser never reaches. The layout check "with all validation errors" cannot be reached either. | `OrderForm.razor` lines with `required`; no `novalidate` in `src`. Checked in headless Chromium: a submit button outside the form with `form="f"` raises no `submit` event while a `required` input of `f` is blank, does so once it is filled, and does so with a blank input if the form has `novalidate`. | Decide the behavior for the new form explicitly. `novalidate` on `create-order-form` gives what the plan describes; `OrderForm` can stay as it is. A test should assert the attribute, because bUnit shows no difference otherwise, and the Chromium check should tap "Create order" on the untouched form. |
| 2 | note | "`Features/Orders`: page", `GetControls`; `DoubleTapOnRemoveDoesNotCreateOrder` | The lock protects only the submit button. After a tap on "Remove", the next card moves up, so the second tap of a double tap can remove the next volume as well. The second tap of a double tap on "Order selected" can also hit "Remove" on the page that has just opened. Nothing reports the loss, and the order is created without a volume the user chose, which the plan wants to avoid for unavailable volumes. | `CollectionPage.IsLocked` is only checked in `SubmitAsync`; the plan gives `OrderDraftItemEntry` no lock. The items are already part of `GetControls`. | Pass `IsLocked` to `OrderDraftItemEntry` and ignore or disable "Remove" while it is set; extend the double tap test by the number of remaining items. |
| 3 | note | "`Features/Orders`: page", State | The draft must not be created before the load, and a lazy property "read only in the loaded branch" is suggested. `GetControls`, however, contains the items and is called after every rendering and by `IsLocked`, so also before the load. Reading the draft there creates it too early, with the date in the time zone of the browser and with every preselected volume unknown. No named test says that it opens the page before the load, which is the normal case for a direct call of `/orders/new`. | `CollectionPage.OnAfterRenderAsync` and `IsLocked` call `GetControls` unconditionally; `CollectionCalendar.GetTimeZone` falls back to the local time zone while `Store.TimeZone` is `null`. | State that `GetControls` reads the items only when the store is loaded. Let `PageWaitsForCollection` render first and pull afterwards, with a selection and a configured time zone whose date differs from the local one, and assert items and order date. |
| 4 | note | "`Features/Orders`: draft and command", `OrderDraftItem` | The snapshot holds only the `VolumeDto`. If the edition or the series is deleted in the meantime, `FindEdition` and `FindSeries` return `null` as well, and the marked item is only called "Volume 3". With several series in the draft, the user cannot tell which one to remove. | `OrderItemEntry.Title` drops the series if it is not found; `CommandProjection.DeleteSeries` and the server tombstone series, editions and volumes together. | Keep the texts or the series and edition in the draft item too, and let the test for the deleted volume delete the whole series. |
| 5 | note | "`Features/Orders`: components", `OrderVolumePicker` and `OrderableEditions` | It is not said when `OrderableEditions.Create` runs. If it runs while rendering, every key press in the search and every change on the page sorts and groups the whole collection again. | `SeriesListPage.razor.cs` keeps `_entries` and only rebuilds them on `Store.Changed`. `CollectionPage.OnCollectionChanged` is private, so the pattern is not inherited. | Name the place that keeps the list, for example the picker with its own subscription as in `SeriesListPage`. |
| 6 | note | "`Features/Orders`: page", item inputs outside the `<form>` | In `OrderItemForm` the validation of the browser stops a partly entered delivery date. Outside a form nothing does: such a date is reported as empty, so the order is created without a date although the field still shows a part of it. | A date input reports an incomplete date as an empty value, and `OrderItemInput.ExpectedDeliveryDate` has no error state. Derived from the code and the behavior of date inputs, not reproduced. | Accept it and say so, or check it in the Chromium run and decide then. |

## Previous findings

_N/A._

## Maintainer questions

_None._ Finding 1 needs no question: the plan already describes the behavior that is wanted, only the way to it is missing.

## Checked

- Coverage: read #26 through the API (no comments) and mapped every scope item and criterion to the plan. Nothing is dropped; the departure from "default: release date" is maintainer answer 1 and is listed as a concept change. All five answers in `00-lead.md` are in the plan.
- Premise, dependencies: #21 and #25 are closed.
- Premise, server and projection: `CreateOrderCommand`, `SyncCommandValidator.AreItemsValid`, `OrderCommandHandler.CreateAsync` and `CommandProjection.CreateOrder` exist and set every volume to `Ordered`. `OrderingSetsVolumesToOrdered` exists in `OrderCommandApiTests` and `OrderProjectionTests`, with three volumes in one order.
- Premise, unanswered order: `SyncService.PullAsync` discards the abandoned commands also when the pull fails, so an order found afterwards is stored on the server.
- Premise, page base: `CollectionPage` keeps unanswered commands, checks the lock in `SubmitAsync` and works without `StartVisit`. `PageTests` renders the page without a loaded store and expects heading and document title.
- Concept: compared with sections 6.2, 7.1, 9 and 10. Ordering a volume that is already ordered is allowed; a received one is not. The planned changes to section 10 cover the new behavior.
- Conventions: reads from the store, writes one command through the dispatcher, no entity, migration, setting or dependency. Keys are given in both languages; the reused keys I looked up exist.
- Tests: `CollectionServerStub` applies `CreateOrderCommand`, so the test for the first criterion can assert the status after the pull. Both criteria have a test that fails without the change. No integration test is missing, because the behavior of the server stays the same. Exception: finding 1.
- Simplicity: the extracted components follow `EditionFields`; `TitleSearch` and `OrderItemRules.CanBeOrdered` replace duplicates. Passing the selection through the history entry needs no state that has to be cleared.
- Not checked: that bUnit sets and clears `HistoryEntryState` as the plan says, and the behavior of `/orders/new` after a reload.

## Follow-up candidates

_None._
