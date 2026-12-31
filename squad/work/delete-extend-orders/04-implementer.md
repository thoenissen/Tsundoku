Role: implementer
Commit: 3fe8f84
Verdict: #91: done; #95: done

Implemented plan: `02-planner.md`, with the test notes 1, 2 and 4 of `03-plan-reviewer.md`.

## #91

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Orders/DeleteOrderCommand.cs`, `Sync/SyncCommand.cs`, `Sync/SyncCommandValidator.cs` | New command `DeleteOrder` | Deletion |
| `src/Tsundoku.Shared/Features/Orders/OrderItemRules.cs` | Documentation: the rule also covers items deleted with their order | Status per 7.1 |
| `src/Tsundoku.Server/Features/Orders/OrderCommandHandler.cs`, `Sync/SyncCommandExecutor.cs` | `DeleteAsync` and its dispatch; private helper `IsOpen`, also used by `CancelItemAsync` | Tombstones, status per 7.1 |
| `src/Tsundoku.Client/Features/Sync/CommandProjection.cs` | `DeleteOrder`; the reset of a volume is shared with `CancelOrderItem` as `ResetVolumeWithoutOpenItem` | Status per 7.1 |
| `src/Tsundoku.Client/Features/Orders/`: `DeleteOrderConfirmation.razor(.cs)`, `OrderCommands.cs`, `OrderDetailEditor.cs`, `OrderDetailPage.razor(.cs)` | Action, confirmation, loading indicator while the deletion runs, opening of the order list | Disappears from the app |
| `SharedResources.resx`, `SharedResources.de.resx` | `OrderDetail.Delete`, `OrderDetail.DeleteQuestion` | `en` and `de` |
| `docs/concept.md` | 6.2, 7.1, 9 (list of commands), 10 (`/orders/{id}`) | Rules recorded |

### Deviations from the plan

_None._

### Tests

- `OrderProjectionTests` and `OrderCommandApiTests`: `DeletingOrderDeletesItems`, `DeletingOrderResetsVolumesToWishlist`, `DeletingOrderKeepsVolumeWithOpenItemInOtherOrder`, `DeletingOrderKeepsReceivedVolume`, `DeletingOrderKeepsManualStatus`, `AddingToDeletedOrderHasNoEffect` / `AddingToDeletedOrderIsRejected`.
- `OrderCommandApiTests.DeletingChangedOrderIsConflict` (review note 2).
- `ClientSynchronizationTests.ProjectionMatchesServerForDeletedOrder`, which also compares all items regardless of their order (review note 1).
- `SyncCommandApiTests`: `EveryCommandTypeIsHandled`, `ChangeOfUnknownEntityIsRejected` and `DeletingDeletedEntityChangesNothing` cover the command. In the last one, the expected version of the volume rose from 2 to 4, because the volume is now ordered and reset before it is deleted.
- `SyncTestData.CreateOrderCommands` contains the command.
- `OrderDetailPageTests`: `OrderIsDeletedAfterConfirmation`, `DeletionCanBeCancelled`, `RunningDeletionShowsLoadingIndicator`, `UnansweredDeletionOpensOrders`, `UnansweredDeletionOfStoredOrderIsRepeated`, `RejectedDeletionIsReported`, `DoubleTapDoesNotDeleteOrder`. They failed before the page was changed.

### Repairs

_N/A._

### Follow-up candidates

_None._

## #95

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Orders/OrderItemsDraft.cs`, `OrderDraft.cs` | Item list extracted; `OrderDraft` delegates to it | Reuse of the flow |
| `OrderVolumePicker.razor.cs` | Optional `ExcludedVolumeIds` | Answer to Q3 |
| `AddOrderItemsForm.razor(.cs)` | Form with search, chosen volumes and actions | Volume appears in the order |
| `OrderDetailPage.razor(.cs)`, `OrderDetailEditor.cs`, `OrderDetailProblem.cs` | Action in every state of the order, selection, validation, message for refused volumes | Both functional criteria |
| `OrderCommands.cs` | `AddItems`; the ascending identifiers are shared with `Create` | Order of the items |
| `OrderDraftItem.cs`, `OrderDraftItemEntry.razor.cs` | Documentation: also for an existing order | - |
| `wwwroot/css/app.css` | `.order-actions`: space below the actions of the page | Layout check |
| `SharedResources.resx`, `SharedResources.de.resx` | `OrderDetail.AddItems`, `OrderDetail.ItemsNotAdded`; changed `CreateOrder.VolumeUnavailable` | `en` and `de` |
| `docs/concept.md` | 10 (`/orders/{id}`) | - |

### Deviations from the plan

- The discarded selection after a change of the order is tested in its own test, `OtherOrderDiscardsSelection`, instead of an extension of `OtherOrderResetsPage`.

### Tests

- `OrderDetailPageTests`: `VolumesAreAdded`, `AddedItemHasDefaults`, `AddedVolumeReopensCompletedOrder`, `VolumeWithOpenItemIsNotOffered` (starts with an edition without offered volumes, review note 4), `ChosenVolumesStayWhileRequestRuns` (review note 4), `AddingWithoutVolumesIsNotSent`, `InvalidPriceOfAddedVolumeIsNotSent`, `VolumeReceivedInMeantimeBlocksAdding`, `RejectedVolumeIsReported`, `UnansweredAdditionIsRepeated` (request lost and answer lost), `AddingCanBeCancelled`, `DoubleTapOnRemoveRemovesOneItem`, `DoubleTapThatOpensFormChangesNothing`, `OtherOrderDiscardsSelection`. They failed before the page was changed.
- `CreateOrderPageTests`: only the constant `UnavailableText` changed.

### Repairs

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 435 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`.
- `dotnet test -c Release --filter "Category!=Integration"`: client 856 passed, server 235 passed, 0 failed.
- `docker info` fails here, so the integration tests did not run in their regular form. They ran in a copy of the tree outside the repository, whose `PostgreSqlFixture` used a local PostgreSQL 16 instead of the container (`postgres:19`): 196 of 206 passed, including all new and changed ones. The other 10 (`ContainerImageTests`, `PostgreSqlContainerTests`) need Docker itself. CI runs all of them.

### Layout check

- **How:** the published client in Chromium (Playwright) against a stubbed API with a Content Security Policy that only allows own styles. Widths 360 and 390 (phone, touch) and 1280 (desktop), each in `de` and `en`; 20 states each, 120 screenshots.
- **States:** order with the three actions; delete confirmation, also with a long shop name, running, and unanswered; order list after the deletion; add form empty, without matches, with results, without a selection, with two volumes, with an invalid price, running, with one refused volume, and unanswered with a volume received in the meantime; order after adding; completed order; `/orders/new` with an unavailable volume.
- **Checked by the script:** no horizontal overflow, nothing outside its card, no console errors, the three buttons in their order, the space below them, open volumes of the order not offered, the bar at the end of the page not covering the last item, no "does not exist" while deleting.
- **Looked at:** 29 screenshots on contact sheets: 16 of `de` at 390 pixels (taken before the fix below), 13 of the other combinations except `en` at 390 pixels (taken after it). The remaining ones were only checked by the script.
- **Result:** one problem, fixed: the heading of the items stuck to the action buttons (`.order-actions`). After the fix the script reports `no problems`. In German, the three buttons stand below each other on a phone; in English, two of them share a row.
- The date fields show the American format because the browser formats them in its own language, not in that of the page.
- **Run again** (scripts and screenshots are only in the scratchpad of the session, `/tmp/claude-0/s/234095932370/scratchpad/layout/`):

  ```shell
  L=/tmp/claude-0/s/234095932370/scratchpad/layout
  dotnet publish src/Tsundoku.Client -c Release -o $L/publish --artifacts-path $L/artifacts
  node $L/check.js            # all; or one combination: node $L/check.js de-390
  ```

  The screenshots are in `$L/shots/<language>-<width>-<state>.png`. `cd $L && node sheet.js <out.png> <width> <name> ...` puts several next to each other. In full-page screenshots of a scrolled page the fixed navigation appears in the middle; this is caused by the capture.

### Follow-up candidates

- **German labels of the bottom navigation touch each other on a phone.** At a width of 390 pixels, "Bestellungen" and "Einstellungen" stand without a gap; at 360 pixels both are cut off ("Bestellun…", "Einstellun…"). This concerns every page and is not caused by this change. The bar belongs to `src/Tsundoku.Client/Layout`.
