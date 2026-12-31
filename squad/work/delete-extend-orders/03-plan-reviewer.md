Role: plan-reviewer
Commit: cc732058f3d7b49d413e36ff09dfd62c6a2ce129
Verdict: #91: approve; #95: approve

Reviewed plan: `02-planner.md`. All findings are notes; none blocks the implementation.

## #91

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Tests, `ProjectionMatchesServerForDeletedOrder` | The comparison of snapshots cannot see an item that was left behind when its order was deleted, so equal snapshots do not prove that both sides deleted the items. | `CollectionSnapshot` (server tests) builds `OrderItems` from the visible orders only: `Orders.SelectMany(order => store.GetOrderItems(order.Id))`. | Also assert on `CollectionStore.GetOrderItems()` (all items, regardless of their order) for both clients. The two `DeletingOrderDeletesItems` tests cover the rule itself, so the criterion is proved without it. |
| 2 | note | Approach, server step 5 | The plan states that a deletion based on an old version is applied and logged as a conflict, but names no test for it. | `OutdatedBaseVersionWinsAndIsLogged` in `SyncCommandApiTests` only covers `UpdateSeries`; no `DeletingOrder…` test of the plan sends an outdated version. Returning `Applied()` instead of `Changed(command, order)` would pass every named test. | Add one assertion or test in `OrderCommandApiTests`: change the order, delete it with the earlier version, expect `Conflict` and the deleted order. |

### Previous findings

_N/A._

### Maintainer questions

_None._ Q1, Q2 and Q4 are answered, and the plan applies the answers.

### Checked

- **Coverage:** both functional criteria have named tests on the server and the client. The tombstones in the change feed are asserted by reading from an earlier cursor, which `SyncApiTestBase.GetChangesAsync(since)` supports.
- **Premise:** read `OrderCommandHandler`, `EditionCommandHandler.DeleteAsync`, `OrderItemUpdater`, `SyncCommandOutcome`, `SyncCommandExecutor`, `SyncCommandValidator`, `CommandProjection`, `CollectionPage`, `SeriesDetailPage`, `VolumeDetailPage` and `DeleteVolumeConfirmation`; they are as the plan describes. #24 and #25 are closed.
- **Status rule:** walked through two open items of one volume in the order, an open item in another order, a received volume with a remaining open item, a manual status, and a cancelled item with a volume set back to `Ordered`. Server steps 2 to 4 and the projection give the same status, and the version of a volume rises at most once.
- **Soft delete:** all foreign keys are set to `DeleteBehavior.ClientNoAction` in `TsundokuDbContext`, so removing the items and the order together follows the pattern of editions and volumes.
- **Page after the deletion:** `DispatchAsync` pulls before the outcome is shown, so `Order == null` identifies a stored deletion for both `Answered` and `Unanswered`. After a failed request the projection is rolled back and the page with "Try again" returns.
- **Versions in `EveryCommandTypeIsHandled`:** the order has version 2 after `UpdateOrder`, and the received volume keeps version 6, as stated.
- **Readers of orders:** order list, dashboard, series filter and order history read the store, which hides deleted entities; no change is needed.
- **Concept:** 6.2, 7.1, 9 and 10 are updated; section 9 already describes later changes to a deleted order as rejected.
- **Conventions:** command through the client data layer, no `ExecuteDelete`, no model change and therefore no migration, both languages, no new setting.

### Follow-up candidates

_None._

## #95

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 3 | note | Page (excluded volumes) and Notes | A duplicate open item needs no simultaneous change. If another device adds a volume that is already in the open draft, it stays selected and valid even after a pull has shown the new item, because the draft is subtracted from the excluded volumes and `IsAvailable` only checks the status. The note in the plan says "at the same time". | Plan: "those with an open item in this order, minus the ones in the draft"; `OrderDraftItem.IsAvailable` checks `OrderItemRules.CanBeOrdered`, which accepts `Ordered`. | Acceptable as it is: the server allows it, the entry shows the volume as ordered, and an item can be cancelled. The answer to Q3 only concerns what the picker offers. Do not mark such entries as unavailable without telling them apart from the page's own pending or unanswered items. |
| 4 | note | Tests, `VolumeWithOpenItemIsNotOffered` | Two stated behaviors have no named assertion: an edition whose volumes are all excluded is left out, and the chosen tiles stay while the request runs. In the described test the edition keeps other volumes, so an edition with an empty grid would not be noticed. | The fixture of `OrderDetailPageTests` has one edition; the test needs offered volumes in it. | Assert once with only the two ordered volumes of the fixture that the search shows `CreateOrder.NoMatches`, and assert the tiles while an answer is pending. |

### Previous findings

_N/A._

### Maintainer questions

_None._ Q3 and Q4 are answered, and the plan applies the answers.

### Checked

- **Coverage:** both functional criteria have named page tests, and the price and date defaults of the scope are covered by `AddedItemHasDefaults`. The coupling with the status is covered by the existing tests the plan names.
- **Premise:** `AddOrderItemCommand` has its validation, server handler and projection. `OrderDraft.IsValid` requires a valid `OrderInput`, so it cannot be used unchanged. `OrderOverview.CreateEntry` derives the state from the items. #25 and #26 are closed.
- **Server tests:** unknown order, unavailable volume and existing ID are covered in `OrderCommandApiTests`; the case of a deleted order is added with #91.
- **Several commands:** the concept (section 9) defines a bulk change as several commands in one request that do not affect each other. The retry sends the same instances, which the server reports as `Duplicate`.
- **Page rules:** the draft and the error flag belong to `GetControls`; the plan names the restriction that nothing in it may change before `SubmitAsync`. The draft is discarded on closing and on a new visit.
- **Order of the items:** `CollectionStore.GetOrderItems` sorts by ID, so IDs that ascend by one millisecond keep the chosen order.
- **Simplicity:** picker, item entry, item input and texts are reused. Extracting the item list from `OrderDraft` avoids a second copy; the unchanged `CreateOrderPageTests` guard it.
- **Changed text:** `CreateOrder.VolumeUnavailable` is used in `OrderDraftItemEntry` only, and `CreateOrderPageTests` is the only test with the old text.
- **Concept:** the row `/orders/{id}` in section 10 is updated; 7.1 already covers adding a volume and the derived completion.

### Follow-up candidates

_None._

## Whole run

- Checked by reading the issues, the concept, the code and the tests. No build or test was run, because the plan changes no code.
- `docker info` fails here, as the plan states, so the new server tests run in CI only.
- The layout check requested by the maintainer is part of the plan, with the states to look at.
