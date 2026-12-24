Role: planner
Commit: 57e40cec328178cff9190c597fea9805f5ae9618
Verdict: plan ready

This handover replaces `01-planner.md` and `02-planner.md`. It includes all maintainer answers of `00-lead.md` and addresses all findings of `03-plan-reviewer.md`.

## Goal

Orders become part of the shared collection: an order has a shop, a date, a link and a number, and contains volumes of any series. Ordering a volume sets it to `Ordered`, receiving it also marks its order item as delivered, and cancelling an item puts a volume that is still `Ordered` back on the wishlist unless another open item exists. The volume page and the bulk edit already send `SetVolumeStatus(Received)`, so receiving a volume there completes its order item too. A received volume cannot be ordered, a delivered item cannot be cancelled, and correcting `Received` back to `Ordered` reopens the item. There is no new UI: the order pages are #25 and #26. This issue delivers the entities, the commands, the change feed and the client data layer they build on.

## Acceptance criteria

Where a test name stands without a class, it exists in both `OrderProjectionTests` (client) and `OrderCommandApiTests` (server).

| Criterion | Met by | Test |
|---|---|---|
| All rules from section 7.1 are covered by tests: adding an item sets `Ordered` | `OrderCommandHandler.CreateAsync` / `AddItemAsync`, `CommandProjection` | `OrderingSetsVolumesToOrdered`, `OrderWithUnavailableVolume*`, `AddingUnavailableVolume*` |
| ... receiving sets `Received`, `ReceivedAt`, and `DeliveredAt` on the open item | `VolumeCommandHandler` (`MarkVolumeReceived` and `SetVolumeStatus`), `OrderItemUpdater`, `CommandProjection` | `ReceivingDeliversOpenItem`, `ReceivingDeliversOnlyFirstOpenItem`, `ReceivingAgainChangesNothing` |
| ... cancelling resets to `Wishlist` unless another open item exists | `OrderItemRules.GetStatusAfterCancellation`, handler, projection | `OrderItemRulesTests`, `Cancelling*`, `DeliveredItemCannotBeCancelled` |
| ... `ReceivedAt` is kept or cleared with the status | exists: `VolumeReceipt` | exists: `VolumeReceiptTests`, `StatusChangeMaintainsReceivedAt` (both projects) |
| ... a volume is missing if `NotOwned` or `Wishlist` | exists | exists: `SeriesFilterTests.MissingVolumesAreFound` |
| ... pre-ordered is derived | not here: #27 implements it and lists its tests (see Notes) | #27 |
| A volume can be received without an order | `MarkVolumeReceivedCommand` does not require an item | `VolumeIsReceivedWithoutOrder` |
| Code, comments and documentation are in English | all files | review |
| Formatter applied, no warnings, tests added and passing | commands of `AGENTS.md` | `TsundokuDbContextTests.MigrationsMatchModel` and the whole suite |

## Approach

### Shared (`src/Tsundoku.Shared/Features/Orders`)

- `OrderDto : SyncEntityDto` (`Shop`, `OrderDate` as `DateOnly`, `Url`, `OrderNumber`) and `OrderItemDto : SyncEntityDto` (`OrderId`, `VolumeId`, `Price`, `ExpectedDeliveryDate` as `DateOnly?`, `IsCancelled`, `DeliveredAt` as `DateTimeOffset?`).
- Commands, following the `VolumeDataCommand` pattern:

| Command | `EntityId` | Values |
|---|---|---|
| `CreateOrderCommand : OrderDataCommand` | order | order values, `Items` |
| `UpdateOrderCommand : OrderDataCommand` | order | order values |
| `AddOrderItemCommand : OrderItemDataCommand` | new item | `OrderId`, `VolumeId`, item values |
| `UpdateOrderItemCommand : OrderItemDataCommand` | item | `Price`, `ExpectedDeliveryDate` |
| `CancelOrderItemCommand` | item | none |
| `MarkVolumeReceivedCommand` (in `Features/Volumes`) | volume | none |

- `CreateOrderCommand.Items` is an `IReadOnlyList<CreateOrderItem>` (`Id`, `VolumeId`, `Price`, `ExpectedDeliveryDate`). One command instead of an order plus one command per item, because each command is its own transaction: a batch could leave an order with only some of its volumes. The client generates the item IDs, so the projection and the server create the same items.
- `OrderLimits`: `ShopLength` 200, `UrlLength` 2048, `OrderNumberLength` 100. It has **no price constants**: the price of an order item uses `VolumeLimits.ListPricePrecision`, `ListPriceScale` and `MaxListPrice`, in the validator and in `OrderItemConfiguration`. Both values are the price of a volume, and one set cannot drift apart. The documentation comments of the three constants say that they also apply to order items. They keep their names, so `VolumeConfiguration` and `VolumeInput` stay unchanged.
- `OrderItemRules`, static and used by both server and client like `VolumeReceipt`:
  - `bool IsOpen(bool isCancelled, DateTimeOffset? deliveredAt)`: neither cancelled nor delivered.
  - `VolumeStatus GetStatusAfterCancellation(VolumeStatus status, bool hasOtherOpenItem)`: `Ordered` without another open item becomes `Wishlist`; every other status stays.

### Shared (`Features/Sync`)

- `SyncCommand`: six `JsonDerivedType` entries, named like the type without `Command`.
- `SyncChangesResponse`: `Orders` and `OrderItems`, both `required`.
- `SyncCommandError`: `VolumeReceived` (the volume to order is already received) and `OrderItemDelivered` (the item to cancel is already delivered).
- `SyncCommandValidator`:
  - `Shop` is a required text, `OrderNumber` an optional one.
  - `Url` can be missing; otherwise it is an absolute `http`/`https` URL within the limit and without NUL. Other schemes are refused because #25 renders the value as a link, so `javascript:` must never be stored.
  - `Price` can be missing and otherwise follows the rules of the list price: rename `IsListPriceValid` to `IsPriceValid` and use it for both.
  - `OrderId` and `VolumeId` are not empty.
  - `Items` is not null, not empty, holds no null entry, no empty `Id` or `VolumeId`, no repeated `Id`, and valid prices. The deserializer accepts null for the list and its entries.
  - `CancelOrderItemCommand` and `MarkVolumeReceivedCommand` carry no values and are valid.

### Server

- `Features/Orders/OrderCommandHandler`, same shape as `VolumeCommandHandler`:
  - **Create:** checks everything before it adds anything. `AlreadyExists` if the order ID or an item ID exists, including tombstones; `Unavailable(volume)` for an unknown or deleted volume; `VolumeReceived` for a received one. Then adds the order and its items and sets every volume to `Ordered`.
  - **Update:** replaces the order values.
  - **AddItem:** same checks for one item, plus `Unavailable(order)`.
  - **UpdateItem:** replaces price and expected delivery date, also on a cancelled or delivered item, so a price can be corrected later.
  - **CancelItem:** an already cancelled item returns `Applied` and changes nothing, in particular not the volume, which may have a new status since. A delivered item is rejected with `OrderItemDelivered`. Otherwise it sets `IsCancelled` and the volume status from `GetStatusAfterCancellation`, so a volume set to `NotOwned` by hand stays `NotOwned`.
- `Features/Orders/OrderItemUpdater` (scoped, on the same context) holds what the other handlers need; it only changes tracked entities and never saves:
  - `DeliverOpenItemAsync(volumeId, deliveredAt, ...)`: the open item that was added first, that is, the smallest `Id` (UUID v7), gets `DeliveredAt`; other open items stay open. No open item: no effect.
  - `ReopenItemAsync(volumeId, receivedAt, ...)`: clears `DeliveredAt` of the item whose `DeliveredAt` equals the volume's old `ReceivedAt`. No match, or no `ReceivedAt`: no effect. Both columns get the same instant in the same save, so they stay equal after PostgreSQL rounds them.
  - `RemoveItemsAsync(volumeIds, ...)`: tombstones the items of deleted volumes, whatever their state.
  - Load the items of the volume and filter them in memory with `OrderItemRules.IsOpen`, so the rule exists once.
- `VolumeCommandHandler`: `MarkReceivedAsync` and `SetStatusAsync` share one private method that takes the new status. It reads the clock once and uses that instant for `ReceivedAt` and `DeliveredAt`.
  - Entering `Received` from another status delivers the open item. Setting `Received` again changes nothing, so two people scanning the same book do not deliver a second order.
  - `Received` to `Ordered` reopens the item that this receipt completed. Capture the old `ReceivedAt` before it is cleared.
  - Every other status change leaves the items alone, for example setting an ordered volume to `Wishlist` or `NotOwned`.
- `DeleteAsync` of the volume, edition and series handlers calls `RemoveItemsAsync` for the volumes it deletes. The order itself stays.
- `SyncCommandExecutor`: new handler dependency and six cases. `SyncExtensions`: register both new classes. `SyncDtoMapper`: two overloads. `ChangeFeedService`: read both tables in the same snapshot **and include them in the cursor maximum**; correct its remarks.

### Data (`src/Tsundoku.Data`)

- Entities `Order` and `OrderItem` derive from `EntityBase`; `OrderConfiguration` and `OrderItemConfiguration` set lengths, precision and the foreign keys without navigation properties, as `VolumeConfiguration` does. `DbSet` properties `Orders` and `OrderItems`.

### Client (`src/Tsundoku.Client/Features/Sync`)

- `CollectionState`: `Orders` and `OrderItems`, in **both** constructors; the copy constructor builds the view.
- `CollectionStore`: `ApplyChanges` takes over both lists. Queries `GetOrders()`, `FindOrder(id)` and `GetOrderItems(orderId)` (ordered by ID). #25 and #28 add further queries with their consumer.
- `CommandProjection`: a further `ApplyToOrder` method next to `ApplyToVolume`, with the same rules as the server:
  - A command the server would reject because of the state has no effect at all; `CreateOrder` is all or nothing. This includes an order or item ID that already exists: `TryAdd` alone is not enough, because the volume status must not change either.
  - `dispatchedAt` is used for both `ReceivedAt` and `DeliveredAt`.
  - Each entity is changed at most once per command through `Change`, so its version rises by one as on the server. Otherwise the next command would be reported as a conflict.
  - `SetVolumeStatus` and `MarkVolumeReceived` share one method; deleting a volume, edition or series also deletes the order items.
- No page changes. The pages report any unknown rejection generically, and none of the commands they send can get a new error.

## Data and migrations

Migration `AddOrders`:

| Table | Columns besides the common fields |
|---|---|
| `orders` | `shop` varchar(200), `order_date` date, `url` varchar(2048) null, `order_number` varchar(100) null |
| `order_items` | `order_id` FK, `volume_id` FK, `price` numeric(10,2) null, `expected_delivery_date` date null, `is_cancelled` boolean, `delivered_at` timestamptz null |

- Add `CreateChangeSequenceTrigger("orders")` and `("order_items")` in `Up`, and `DropChangeSequenceTrigger` for both at the start of `Down`, by hand.
- Indexes: `change_sequence` on both tables, `order_id` and `volume_id`, all created by convention. No unique index: 7.1 allows several open items per volume.
- Format the migration with `reihitsu-format`.

## Localization and configuration

_None._ No text is shown and no setting is needed.

## Concept and documentation

`docs/concept.md`:

- 6.1: the lock rule for code that "reads and then changes series, editions or volumes" also names orders and order items.
- 6.2: mark `Url`, `Price` and `ExpectedDeliveryDate` as optional, and `DeliveredAt` as optional (empty until delivery). State that an order has at least one item when it is created, that `Url` is an `http` or `https` address, and that deleting a volume tombstones its order items, while the order stays.
- 7.1: define an open order item (neither cancelled nor delivered) and extend the rules:
  - A received volume cannot be added to an order.
  - If a volume has several open items, receiving it delivers the one that was added first. The others stay open.
  - Changing `Received` back to `Ordered` reopens the item that this receipt completed. Every other manual status change leaves the order items alone.
  - Replace the cancellation rule: cancelling an order item resets a volume that is `Ordered` to `Wishlist`, unless another open order item exists for it. A volume with any other status keeps it.
  - A delivered item cannot be cancelled. For a return, the volume is first set back to `Ordered`, which reopens the item.
- 9: the feed also contains orders and order items; add the new commands to the examples; the deletion rule also covers orders and order items.

`docs/architecture.md`, section on the client data layer: name orders and order items in the pull, and describe the coupling (`OrderItemUpdater` on the server, `CommandProjection` on the client, shared `OrderItemRules`).

## Tests

Docker is not available in the sandbox, so the integration tests run only in CI. The server implements the coupling separately from the client, so each rule has a test on **both** sides.

**Item IDs in tests.** "Added first" means the smallest UUID v7, and `Guid.CreateVersion7()` is random within one millisecond. Every test with two or more items whose order matters, on both sides, creates the item IDs with explicit times (`Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(...))`, as `CollectionStoreTests` does) and adds the items out of ID order, so that neither chance nor insertion order makes it pass. The factory methods in `SyncTestData` and `SyncCommandFactory` therefore accept an item ID.

### Rules tested on both sides

`tests/Tsundoku.Client.Tests/Features/Sync/OrderProjectionTests` (new, unit) and `tests/Tsundoku.Server.Tests/Features/Sync/OrderCommandApiTests : SyncApiTestBase` (new, integration). The server test reads the result from the change feed. "No effect" means that all orders, items and volumes are unchanged, including versions; on the server the test also asserts the named error.

| Test | Asserts |
|---|---|
| `OrderingSetsVolumesToOrdered` | `CreateOrder` with volumes of three series, and `AddOrderItem`: every volume is `Ordered`, its version rises by one |
| `OrderWithUnavailableVolumeHasNoEffect` (server: `...IsRejected`) | `CreateOrder` with one valid volume and one that is unknown (`NotFound`), deleted (`Deleted`) or received (`VolumeReceived`): no order, no item, and the valid volume keeps its status |
| `AddingUnavailableVolumeHasNoEffect` (server: `...IsRejected`) | `AddOrderItem` to an existing order with an unknown (`NotFound`), deleted (`Deleted`) and received (`VolumeReceived`) volume: no item; the received volume stays `Received` and keeps `ReceivedAt` |
| `AddingToUnknownOrderHasNoEffect` (server: `...IsRejected`) | `AddOrderItem` with an unknown order (`NotFound`): no item, the volume keeps its status |
| `ExistingIdHasNoEffect` (server: `...IsRejected`) | `CreateOrder` with an existing order ID or an existing item ID, and `AddOrderItem` with an existing item ID (`AlreadyExists`): the volume to order keeps its status |
| `ReceivingDeliversOpenItem` | for `MarkVolumeReceived` and `SetVolumeStatus(Received)`: `DeliveredAt` equals `ReceivedAt`; a cancelled item of the volume stays untouched |
| `VolumeIsReceivedWithoutOrder` | `MarkVolumeReceived` on a volume without items sets `Received` and `ReceivedAt` |
| `ReceivingDeliversOnlyFirstOpenItem` | of two open items only the one with the smallest ID is delivered, the other stays open |
| `ReceivingAgainChangesNothing` | with a second open item left, a repeated receipt by either command delivers nothing and keeps `ReceivedAt` and all versions |
| `UndoingReceiptReopensItem` | item 1 is delivered, the volume is set to `Wishlist`, item 2 is added and delivered; `Received` to `Ordered` reopens item 2 only, item 1 keeps its `DeliveredAt`; a new receipt delivers item 2 again with the new `ReceivedAt`. On the server this also proves that both `timestamptz` values are equal after storage |
| `OtherStatusChangesKeepItems` | `Ordered` to `Wishlist` and `NotOwned` leave the item open; `Received` to `Wishlist` and `NotOwned` leave it delivered, and a following change to `Ordered` does not reopen it |
| `CancellingResetsVolumeToWishlist` | the only open item |
| `CancellingKeepsVolumeWithOtherOpenItem` | stays `Ordered` |
| `CancellingKeepsReceivedVolume` | the second open item of a volume that was received through the first: stays `Received`, keeps `ReceivedAt` |
| `CancellingKeepsManualStatus` | a volume set to `NotOwned` by hand stays `NotOwned`; the item is cancelled |
| `CancellingAgainKeepsNewStatus` | cancelling a cancelled item (server: `Applied`) does not touch a volume that was set to `Ordered` by hand since |
| `DeliveredItemCannotBeCancelled` | no effect (server: `OrderItemDelivered`); after `Received` to `Ordered` the same item can be cancelled and the volume becomes `Wishlist` without `ReceivedAt` |
| `DeletingVolumeDeletesOrderItems` | through volume, edition and series; open, cancelled and delivered items are deleted, the order and items of other volumes stay; updating or cancelling a deleted item then has no effect (server: `Deleted`) |
| `UpdatingReplacesEveryValue` | `UpdateOrder` and `UpdateOrderItem`, also on a delivered item; optional values can be removed. The server test also proves that creating stores every value |

### Client (`tests/Tsundoku.Client.Tests`; tests of shared code live here too)

- `Features/Orders/OrderItemRulesTests` (new): `IsOpen` for open, cancelled and delivered; `GetStatusAfterCancellation` for all four statuses, with and without another open item.
- `Features/Sync/CommandProjectionTests`: `AssertNoEffect` also compares `Orders` and `OrderItems`, otherwise it proves nothing for the new commands. `CommandsForUnavailableEntitiesHaveNoEffect` excludes the two new creating commands, which have the cases above; it covers the other four with unknown and deleted entities.
- `Features/Sync/SyncCommandValidatorTests`: required shop, optional values, text lengths, prices (limit, decimals, negative) for both creating commands and the item update, URL schemes (`http` and `https` valid; `javascript:`, relative and malformed invalid), empty identifiers, and `Items` null, empty, with a null entry and with a repeated ID.
- `Features/Sync/SyncCommandSerializationTests.EveryCommandTypeSurvivesRoundTrip`: a record compares its list by reference, so `Assert.Equal` fails for `CreateOrderCommand`. Compare the type and use `Assert.Equivalent(..., strict: true)`. The plan review confirmed that this detects a changed ID, price or date.
- `Features/Sync/CollectionStoreTests`: orders and items are added, replaced, hidden when deleted, and returned by the queries; `GetOrderItems` is ordered by ID (explicit times, see above).
- `Features/Sync/SyncTestData` and `CollectionServerStub`: the new commands, DTOs, `CreateChanges`, `Store` and `StubChanges`.

### Server (`tests/Tsundoku.Server.Tests`, integration unless noted)

- `Features/Sync/ClientSynchronizationTests.ProjectionMatchesServerForOrders` (new): one client dispatches one batch: order a volume twice (two open items with explicit times), receive it, set it back to `Ordered`, receive it again and cancel the second item, each with the `BaseVersion` the projection yields.
  - Every result is `Applied`, not `Conflict`.
  - The test copies the store's orders, items and volumes at the first `CollectionStore.Changed`, which is raised before the commands are sent, and compares them with the store after the pull. Everything is equal, including versions; `ReceivedAt` and `DeliveredAt` are compared by presence only, because client and server use their own clocks. The state after the pull alone would not prove this, because it comes from the server.
  - After a pull, a second client sees the same orders, items and volumes.
- `Features/Sync/SyncCommandApiTests.EveryCommandTypeIsHandled`: add the six commands. The test allows one command per type and no conflict, so the volume versions have to account for the coupling.
- `Features/Sync/ChangeFeedApiTests`: `UsersAndCoverImagesAreNotReturned` expects `orderItems` and `orders` as well; an order change moves the cursor and is not returned again.
- `Features/Sync/ChangeFeedServiceTests.FeedReadsOneSnapshot`: add an order with an item to the committed collection.
- `Data/CollectionEntitiesTests`: an order and an item are stored and loaded unchanged.
- `Infrastructure/Database/DatabaseMigrationTests`: the primary keys and indexes of both tables.
- `Features/Sync/SyncCommandExecutorTests`: builds the handlers by hand and needs the new constructor arguments. `SyncCommandFactory`: factory methods for the new commands.
- `Data/TsundokuDbContextTests` (unit) needs no change: it covers the new entities through the model.

## Out of scope

- Order pages, order history, the "has open orders" filter, the create flow, the pre-order derivation and the dashboard: #25, #81, #26, #27, #28.
- Client builders such as `VolumeCommands` for orders: they come with the pages that use them.
- Switching the pages to `MarkVolumeReceived`: `SetVolumeStatus(Received)` has the same effect.
- Deleting an order or an item, and undoing a cancellation: neither the issue nor the concept names them (see Follow-up candidates).

## Open questions

_None._ The maintainer answered all seven; see `Revision`.

## Notes

- `#15` and `#18` are closed; the issue has no comments. The prompt carried no intended solution.
- "All rules from section 7.1" includes the pre-order derivation. #27 depends on this issue and has that rule and its unit tests as its scope, so this plan leaves it there.
- "A volume can be received without an order" already holds through `SetVolumeStatus`. The plan keeps it and proves it for the new command.
- Setting `Ordered` by hand without an order stays possible: section 10 lets the pages set any status.
- A returned book can only be recorded while the volume is still `Received`: if it was set to another status in between, the item stays delivered. The maintainer accepted this with the second cancellation answer.
- The same volume can appear twice in one order: no rule forbids it, and the rule for several open items covers its receipt.
- `AddOrderItem` to a deleted order is rejected by `Unavailable(order)`, but no command can delete an order, so no test is planned for it.
- An app that is still open during the update ignores the new lists. The store is in memory, so the reload after the update loads everything from cursor 0.

## Revision

First revision. Findings of `03-plan-reviewer.md`:

| Finding | Addressed by |
|---|---|
| 1 (blocking): two cancellation rules were not asked | Both answered by the maintainer, see the next table |
| 2 (blocking): no server test for the first open item, reopening, repeated receipt and other status changes | `OrderCommandApiTests`: `ReceivingDeliversOnlyFirstOpenItem`, `UndoingReceiptReopensItem` (with a new receipt), `ReceivingAgainChangesNothing`, `OtherStatusChangesKeepItems`. `ClientSynchronizationTests.ProjectionMatchesServerForOrders` includes the correction and compares the projection with the server |
| 3 (blocking): rejections of `AddOrderItem` not tested | `AddingUnavailableVolume*` (unknown, deleted, received), `AddingToUnknownOrder*` and `ExistingId*` on both sides |
| 4 (note): random order of item IDs | Rule *Item IDs in tests*: explicit times, items added out of ID order, on both sides |
| 5 (note): two sets of price limits | `OrderLimits` has no price constants; `VolumeLimits` and one `IsPriceValid` serve both prices |

Maintainer answers (`00-lead.md`):

| Answer | In the plan |
|---|---|
| Q1: link, price and expected delivery date can be empty; shop and order date are required | `SyncCommandValidator`, nullable columns in `AddOrders`, concept 6.2, `SyncCommandValidatorTests` |
| Q2: deleting a volume, alone or with its edition or series, deletes its order items; the order stays | `OrderItemUpdater.RemoveItemsAsync`, `CommandProjection`, concept 6.2, `DeletingVolumeDeletesOrderItems` |
| Q3: only `Received` back to `Ordered` reopens the item that this receipt completed | `OrderItemUpdater.ReopenItemAsync`, `CommandProjection`, concept 7.1, `UndoingReceiptReopensItem`, `OtherStatusChangesKeepItems` |
| Q4: a received volume cannot be ordered | `VolumeReceived` error, `OrderCommandHandler`, `CommandProjection`, concept 7.1, `OrderWithUnavailableVolume*`, `AddingUnavailableVolume*` |
| Q5: the open item added first counts as delivered; the others stay open | `OrderItemUpdater.DeliverOpenItemAsync`, `CommandProjection`, concept 7.1, `ReceivingDeliversOnlyFirstOpenItem` |
| Cancellation 1: cancelling only resets a volume that is still `Ordered` | `OrderItemRules.GetStatusAfterCancellation`, concept 7.1, `OrderItemRulesTests`, `CancellingKeepsManualStatus` |
| Cancellation 2: a delivered item cannot be cancelled | `OrderItemDelivered` error, `OrderCommandHandler.CancelItemAsync`, `CommandProjection`, concept 7.1, `DeliveredItemCannotBeCancelled` |

## Follow-up candidates

- **Delete an order.** There is no way to remove an order entered by mistake; cancelling all items leaves it in the list as completed. #25 lists "edit order; cancel item" only. Needs a `DeleteOrder` command and a rule for the volumes of its open items.
- **Deletion questions do not mention orders.** `VolumeDetail.DeleteQuestion`, `SeriesDetail.DeleteEditionQuestion` and `SeriesDetail.DeleteSeriesQuestion` in `SharedResources` do not say that order items are deleted too. This matters once orders can be created in the app (#26).
