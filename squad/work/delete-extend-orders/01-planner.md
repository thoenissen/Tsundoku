Role: planner
Commit: 04335db70f8c0998990af00dc1c876b66b1aaf11
Verdict: open questions

The plan is written with the recommended answer to every open question. The questions of both issues are numbered Q1 to Q4.

## #91

### Goal

`/orders/{id}` gets a "Delete order" action with a confirmation. It removes the order and all its items on every device, also if items are delivered or cancelled. Volumes that were only `Ordered` because of this order go back to `Wishlist`; received volumes stay received. Afterwards the order list is shown.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A deleted order and its items disappear from the app and are delivered as deleted in the change feed | `DeleteOrderCommand`, `OrderCommandHandler.DeleteAsync`, `CommandProjection.DeleteOrder`, delete action on `OrderDetailPage` | `OrderCommandApiTests.DeletingOrderDeletesItems`, `OrderProjectionTests.DeletingOrderDeletesItems`, `OrderDetailPageTests.OrderIsDeletedAfterConfirmation` |
| The volumes of the order get the status defined in 7.1, covered on server and client | New rules in 7.1 (Q1, Q2), applied through the shared `OrderItemRules` on both sides | The `DeletingOrder…` tests in `OrderCommandApiTests` and `OrderProjectionTests`, `ClientSynchronizationTests.ProjectionMatchesServerForDeletedOrder` |
| English only | All code, comments and documents | Review |
| Formatter, warning-free build, tests | See `Whole run` | Final checks |
| New UI texts in `en` and `de` | Keys below | Existing resource parity test |

### Approach

**Shared** (`src/Tsundoku.Shared`)

- New `Features/Orders/DeleteOrderCommand.cs`: `public sealed record DeleteOrderCommand : SyncCommand;`, like `CancelOrderItemCommand`.
- `Features/Sync/SyncCommand.cs`: register it with the discriminator `"DeleteOrder"`.
- `Features/Sync/SyncCommandValidator.cs`: add it to the group of commands without values of their own.
- `Features/Orders/OrderItemRules.cs`: reuse `GetStatusAfterCancellation` unchanged and extend its documentation: it also applies to an open item that is deleted with its order. No rename, because the rule is the same.

**Server** (`src/Tsundoku.Server`)

- `Features/Orders/OrderCommandHandler.cs`: new `DeleteAsync(DeleteOrderCommand, CancellationToken)`, shaped like `EditionCommandHandler.DeleteAsync`:
  1. Unknown order: `Rejected(NotFound)`. Already deleted order: `Applied()` without a change.
  2. Load all items of the order. Collect the distinct volumes of its **open** items only. Volumes of delivered or cancelled items are not touched.
  3. For these volumes, load the items that belong to **other** orders and check them with `OrderItemRules.IsOpen`. All items of the deleted order are excluded, so two open items of the same volume in this order do not keep it `Ordered`.
  4. Set each volume once with `GetStatusAfterCancellation`. `RemoveRange` the items, `Remove` the order (soft delete by the interceptor; no `ExecuteDelete`).
  5. Return `Changed(command, order)`, so a deletion based on an old version is applied and logged as a conflict.
- `Features/Sync/SyncCommandExecutor.cs`: dispatch the command.

**Client** (`src/Tsundoku.Client`)

- `Features/Sync/CommandProjection.cs`: case in `ApplyToOrder` and a method `DeleteOrder` with the same rule. No effect if the order is not available. Remember the volumes of the open items, delete the items, then change each remembered volume once (`GetOrderItems(state, volumeId).Any(IsOpen)` now only sees other orders), then delete the order. `Change` raises a version only for an actual change, which matches the server.
- `Features/Orders/OrderCommands.cs`: `Delete(OrderDto order)`.
- `Features/Orders/OrderDetailEditor.cs`: new value `DeleteOrder`.
- New `Features/Orders/DeleteOrderConfirmation.razor(.cs)`, modelled on `DeleteVolumeConfirmation`: parameters `Order`, `IsLocked`, `OnConfirmed`, `OnCancelled`; danger button disabled while locked.
- `Features/Orders/OrderDetailPage.razor`:
  - The paragraph with "Edit order" becomes a `div.edition__actions` with "Edit order", "Add volumes" (#95) and "Delete order", as on `/volumes/{id}`. An open form or confirmation replaces these buttons.
  - In the `Order == null` branch, show `LoadingIndicator` while `IsBusy`, as `VolumeDetailPage` does. The projection hides the order before the server has answered, and "This order does not exist." must not flash up.
- `Features/Orders/OrderDetailPage.razor.cs`: `LeaveAfterDeletion(commands)` as in `SeriesDetailPage`: if `Order` is null and the commands contain a `DeleteOrderCommand`, navigate to `orders`. Call it for `Answered` and `Unanswered` before the present handling. A deletion that did not reach the server keeps the page with the existing "Try again".

No change is needed in the order list, the dashboard or the order history of a volume: they read the store, which leaves out deleted entities.

### Data and migrations

_None._ `Order` and `OrderItem` already support soft delete, and their tables have change-sequence triggers.

### Localization and configuration

Resource keys in `SharedResources.resx` and `SharedResources.de.resx` (texts are part of Q4):

| Key | en | de |
|---|---|---|
| `OrderDetail.Delete` | Delete order | Bestellung löschen |
| `OrderDetail.DeleteQuestion` | Delete the order from "{0}" of {1}? This cannot be undone. An ordered volume goes back to the wishlist unless it is still open in another order. A received volume stays received. | Bestellung bei „{0}“ vom {1} löschen? Das kann nicht rückgängig gemacht werden. Ein bestellter Band kommt zurück auf die Wunschliste, außer er ist in einer anderen Bestellung noch offen. Ein erhaltener Band bleibt erhalten. |

`{0}` is the shop, `{1}` the order date from `ValueText.FormatDate`. The cancel button uses the existing `Common.Cancel`. No settings.

### Concept and documentation

`docs/concept.md`:

- **6.2**, paragraph on creating and deleting orders: deleting an order tombstones its items in every state, the volumes stay and follow 7.1.
- **7.1**, two new rules after the one on cancelling: (1) deleting an order treats each of its open items like a cancelled one: a volume that is `Ordered` becomes `Wishlist`, unless an open item of another order exists; any other status is kept. (2) An order can be deleted in every state; volumes of delivered items keep status and `ReceivedAt`, and volumes of cancelled items keep their status.
- **9**, Push: add `DeleteOrder` to the list of commands.
- **10**, `/orders/{id}`: deletes the order with all its items after a confirmation and then opens the list of the orders.

`docs/architecture.md`: no change; its section on orders and the status of volumes already covers a command that changes several entities on both sides.

### Tests

`tests/Tsundoku.Client.Tests`:

- `Features/Sync/SyncTestData.CreateOrderCommands`: add `DeleteOrderCommand`. This feeds the existing serialization, validator and projection tests that cover every command type, including `CommandsForUnavailableEntitiesHaveNoEffect`.
- `Features/Sync/OrderProjectionTests`:
  - `DeletingOrderDeletesItems`: order with an open, a cancelled and a delivered item; order and all items are deleted, each version raised by one; an unrelated order and its item are unchanged.
  - `DeletingOrderResetsVolumesToWishlist`: the `Ordered` volume of an open item becomes `Wishlist`, version raised once; also with two open items of the same volume in this order.
  - `DeletingOrderKeepsVolumeWithOpenItemInOtherOrder`: volume unchanged, including its version.
  - `DeletingOrderKeepsReceivedVolume`: status, `ReceivedAt` and version unchanged.
  - `DeletingOrderKeepsManualStatus`: an open item whose volume was set to `NotOwned` by hand, and a cancelled item whose volume was set back to `Ordered` by hand; both volumes unchanged.
- `Features/Orders/OrderDetailPageTests`:
  - `OrderIsDeletedAfterConfirmation`: nothing is sent before the confirmation; then one `DeleteOrderCommand` with ID and version of the order, address ends with `/orders`, store no longer has order or items.
  - `DeletionCanBeCancelled`: nothing sent, buttons are back.
  - `RunningDeletionShowsLoadingIndicator`: no "does not exist" text while the answer is pending.
  - `UnansweredDeletionOpensOrders` (stored, answer lost) and `UnansweredDeletionOfStoredOrderIsRepeated` (request failed; the same command is sent again).
  - `RejectedDeletionIsReported`.
  - `DoubleTapDoesNotDeleteOrder`.

`tests/Tsundoku.Server.Tests`, integration tests (`Category=Integration`, run in CI):

- `Features/Sync/SyncCommandFactory`: `DeleteOrder(Guid orderId, long baseVersion = 1)`.
- `Features/Sync/OrderCommandApiTests`: the same five rule tests as in `OrderProjectionTests`. `DeletingOrderDeletesItems` reads the change feed from a cursor taken before the deletion and asserts that the order and all its items are returned with `IsDeleted`. Additionally `AddingToDeletedOrderIsRejected` (`Deleted`), unless an existing test already covers it.
- `Features/Sync/SyncCommandApiTests`: add the command to `EveryCommandTypeIsHandled` (between `MarkVolumeReceived` and `DeleteVolume`, base version 2; its first item is delivered and its second cancelled, so the volume version stays 6), to `ChangeOfUnknownEntityIsRejected`, and a case to `DeletingDeletedEntityChangesNothing`.
- `Features/Sync/ClientSynchronizationTests.ProjectionMatchesServerForDeletedOrder`: an order with an open item, a delivered item, and an item whose volume is open in a second order; after the deletion the projected, the stored and another client's snapshots are equal.

### Out of scope

- Restoring a deleted order; no other deletion in the app can be undone.
- Deleting a single item; cancelling exists for that.

### Open questions

**Q1. What happens to the volumes of the open items when an order is deleted?**

- **A (recommended):** the same as when each open item is cancelled: `Ordered` becomes `Wishlist` unless the volume is open in another order; a status set by hand stays. One rule for both actions. A volume that was `NotOwned` before the mistaken order ends up on the wishlist.
- **B:** back to `NotOwned` instead. The volume leaves the wishlist, even if it was there before the order.

The status before the order is not stored, so it cannot be restored exactly.

**Q2. Can an order with delivered items be deleted?**

- **A (recommended):** yes, and received volumes stay `Received` with their date of receipt. The collection stays right; price, shop and delivery in the order history of these volumes are lost, which the confirmation cannot undo.
- **B:** no. The history is protected, but a mistaken order with a delivered item can only be removed after every such volume was set back to `Ordered` by hand. It would also need an explanation in the page and a new rejection reason.
- **C:** yes, and the received volumes go back to `Wishlist`. This removes a mistaken delivery in one step, but volumes that are on the shelf would count as missing.

### Notes

- If a received volume is set back to `Ordered` after its order was deleted, there is no item left to reopen. It is then `Ordered` without an order, exactly like a volume received without one.
- Adding or changing an item of an order another user has deleted is already rejected with `Deleted`; no new handling is needed.
- An item added by another device does not raise the version of the order, so deleting the order in that moment also removes the new item without a logged conflict.

### Revision

_N/A._

### Follow-up candidates

_None._

## #95

### Goal

`/orders/{id}` gets an "Add volumes" action, also for a completed order. It opens the search and volume grid known from `/orders/new`, lets the user pick one or more volumes, prefills price and expected delivery date per volume, and adds them in one step. The volumes become `Ordered`, and a completed order is open again.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| An added volume appears in the order, and its status changes according to 7.1 | `AddOrderItemsForm` on `OrderDetailPage`, sending one existing `AddOrderItemCommand` per volume | `OrderDetailPageTests.VolumesAreAdded`; the coupling is already covered by `OrderingSetsVolumesToOrdered` in `OrderProjectionTests` and `OrderCommandApiTests` |
| Adding an open item to a completed order makes the order open again | `OrderOverview.CreateEntry` derives the state from the items; the action is offered in every state | `OrderDetailPageTests.AddedVolumeReopensCompletedOrder` |
| English only | All code, comments and documents | Review |
| Formatter, warning-free build, tests | See `Whole run` | Final checks |
| New UI texts in `en` and `de` | Keys below | Existing resource parity test |

### Approach

Only the client changes; command, validation, server handler and projection exist.

**Selection.** `OrderDraft` couples the chosen volumes with the values of a new order (`IsValid` needs a shop), so it cannot be used as it is.

- New `Features/Orders/OrderItemsDraft.cs`: takes over the item list of `OrderDraft` with `Items`, `Add`, `Remove`, and `IsValid(store)` (at least one item, valid prices, every volume still orderable).
- `Features/Orders/OrderDraft.cs`: delegates to it and keeps its public members, so `CreateOrderPage` stays unchanged.

**Picker.** `Features/Orders/OrderVolumePicker.razor(.cs)`: new optional parameter `ExcludedVolumeIds` (`IReadOnlySet<Guid>`, empty by default). `FindMatches` leaves out these volumes and editions without a remaining one, before it limits the number of editions. `/orders/new` does not pass it (Q3).

**Form.** New `Features/Orders/AddOrderItemsForm.razor(.cs)`:

- Shows the picker, the message that no volume is chosen, one `OrderDraftItemEntry` per volume, and the buttons "Cancel" and "Add volumes".
- Only raises events (volume toggled, item removed, changed, submitted, cancelled).
- Uses buttons instead of a `<form>` element, so that the enter key in the search does not submit; `CreateOrderPage` separates them for the same reason.
- Follows the layout of `/orders/new`: picker in a card, one `card order-draft-item` per volume, `form__actions create-order-actions`. No cards inside cards.

**Page.** `Features/Orders/OrderDetailPage.razor(.cs)`, `OrderDetailEditor.AddItems`:

- The page owns the `OrderItemsDraft` and the flag whether errors are shown, because both belong to `GetControls` (`docs/architecture.md`, "Commands that depend on each other"). `GetControls` gets the draft items with their availability and the flag, as in `CreateOrderPage`.
- Opening the form creates an empty draft; `CloseEditor` and a new visit discard it.
- It injects `CollectionCalendar` for the default delivery date.
- Excluded volumes: those with an open item in this order, minus the ones in the draft. The second part keeps the chosen tiles in place while the request runs, because the projection already shows the new items.
- Toggling checks `CanSubmit` but not the lock, so several volumes can be picked in a row. Removing checks both. Same rules as `CreateOrderPage`.
- Submitting invalid values shows the errors and `CreateOrder.InputInvalid` in the action bar and sends nothing. Nothing in `GetControls` may change before a valid `SubmitAsync`, otherwise the page locks itself.

**Commands.** `Features/Orders/OrderCommands.cs`: `AddItems(OrderDto order, IReadOnlyList<OrderDraftItem> items, DateTimeOffset now)` returns one `AddOrderItemCommand` per volume with `BaseVersion` 0. The IDs ascend by one millisecond per item as in `Create`, so the items keep the order in which they were chosen, after the existing ones.

**Outcome.** All commands go in one request, but each is atomic on its own (concept section 9), so one can be rejected while the others are applied.

- All applied: the form closes, the items are in the list.
- At least one rejected: the form closes, the added ones are in the list, and a new `OrderDetailProblem.ItemsNotAdded` says that not every volume was added. "The change could not be saved." would be wrong here.
- No answer: the form stays, everything is blocked, and "Try again" sends the same commands, so nothing is added twice.

A bulk command was rejected: the issue names the existing command, and the concept defines a bulk change as several commands in one request.

### Data and migrations

_None._

### Localization and configuration

Texts are part of Q4.

| Key | en | de |
|---|---|---|
| `OrderDetail.AddItems` (new) | Add volumes | Bände hinzufügen |
| `OrderDetail.ItemsNotAdded` (new) | Not every volume could be added. Check the items of the order. | Nicht alle Bände konnten hinzugefügt werden. Prüfe die Positionen der Bestellung. |
| `CreateOrder.VolumeUnavailable` (changed) | This volume was received or deleted in the meantime. Remove it to continue. | Dieser Band wurde inzwischen erhalten oder gelöscht. Entferne ihn, um fortzufahren. |

The changed text ends with "to create the order" today, which is wrong on the page of an order. All other texts of the form reuse existing `CreateOrder.*` and `Common.*` keys. No settings.

### Concept and documentation

`docs/concept.md`, section 10, `/orders/{id}`: adds volumes of any series with the search, the volume grid and the defaults of `/orders/new`; volumes with an open item in this order are not offered; the volumes are added one by one, and a message says if some could not be added.

Section 7.1 already covers the status of an added volume and the derived completion; no change.

### Tests

`tests/Tsundoku.Client.Tests/Features/Orders`:

- `OrderDetailPageTests`:
  - `VolumesAreAdded`: two volumes chosen, one with changed price and date; one request with two `AddOrderItemCommand` with the ID of the order and the entered values; both items are listed after the existing ones in the chosen order; the volumes are `Ordered`; the form is closed.
  - `AddedItemHasDefaults`: list price and future release date are prefilled; a past release date leaves the date empty.
  - `AddedVolumeReopensCompletedOrder`: an order with only delivered and cancelled items shows "Completed", after adding a volume "Open".
  - `VolumeWithOpenItemIsNotOffered`: a volume with an open item in this order is missing in the picker; one whose item was cancelled, and one that is only ordered elsewhere, are offered.
  - `AddingWithoutVolumesIsNotSent` and `InvalidPriceOfAddedVolumeIsNotSent`: message shown, nothing sent.
  - `VolumeReceivedInMeantimeBlocksAdding`: after a pull the entry is marked and nothing is sent until it is removed.
  - `RejectedVolumeIsReported`: one of two commands rejected; the other item is listed and the new message is shown.
  - `UnansweredAdditionIsRepeated`: the same command IDs are sent again, and every item exists once.
  - `AddingCanBeCancelled`: nothing sent; opening the form again starts empty.
  - `DoubleTapOnRemoveRemovesOneItem`.
  - Extend `OtherOrderResetsPage`: the open form and its selection are discarded.
- `CreateOrderPageTests`: adapt the constant `UnavailableText` to the changed text; every other test stays as it is and proves that extracting `OrderItemsDraft` changed nothing.

No new server tests: adding to an existing order, to an unknown order, with an unavailable volume and with an existing ID are covered by `OrderCommandApiTests`.

### Out of scope

- Adding a volume to an existing order from the page of a series or volume; the issue only names `/orders/{id}`.
- A server rule against two open items of one volume in the same order. `AddOrderItem` accepts them today, and existing tests rely on it.

### Open questions

**Q3. Can a volume that is already open in this order be added a second time?**

- **A (recommended):** no, the picker does not offer it. This matches `/orders/new`, where every volume is part of the order at most once. A volume whose item in this order was cancelled can be added again and gets a new item. Volumes ordered elsewhere are offered with their status, as on `/orders/new`.
- **B:** yes. Two copies of a volume could be recorded in one order, but the collection counts a volume only once, and a second tap by mistake creates a duplicate that has to be cancelled.

**Q4. Are the placement and the texts right? (both issues)**

- **A (recommended):** "Edit order", "Add volumes" and "Delete order" stand next to each other below the values of the order, as the actions on `/volumes/{id}`. After a deletion the order list opens. The texts are the ones in the two tables above, including the changed text on `/orders/new`.
- **B:** other texts or another place, as you name them.

### Notes

- Two devices adding the same volume to the same order at the same time create two items, because only the picker prevents it. The user can cancel one of them.
- The state "open" or "completed" is never stored, so the second criterion needs no change in the domain logic, only the action and a test.
- The search field of `OrderVolumePicker` keeps its ID `create-order-search`; the two pages never show it together.

### Revision

_N/A._

### Follow-up candidates

_None._

## Whole run

- **Order of work:** #91 shared, server and projection; #91 page; then the extraction of `OrderItemsDraft`, and #95. Both issues change `OrderDetailPage`, `OrderDetailEditor`, `OrderCommands`, the resources and the `/orders/{id}` row of the concept.
- **Final checks:** `reihitsu-format --force` over the changed paths, `reihitsu-format --check`, `dotnet build -c Release`, `dotnet test -c Release`.
- **Docker:** `docker info` fails in this environment, so the new server tests can only be compiled here (`--filter "Category!=Integration"`); CI runs them.
- **Layout check (answer of the maintainer in `00-lead.md`):** Chromium against a stubbed API, at phone and desktop width, in German and English, with scripts and screenshots outside the repository. States to look at: `/orders/{id}` with the three buttons (they have to wrap on a phone), delete confirmation, add form empty, with search results, with two chosen volumes, with errors, and with the action bar; `/orders/new` with an unavailable volume, for the changed text. Chromium is installed in `/opt/pw-browsers` and `/usr/bin/google-chrome`.
- **CSS:** existing classes should be enough. Add rules to `wwwroot/css/app.css` only if the layout check shows a problem.
