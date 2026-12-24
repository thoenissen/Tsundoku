Role: planner
Commit: 559da363a9f32b8277d409be072cba804d0026cd
Verdict: open questions

The plan is written for the recommended answers (Q1–Q5 under `Open questions`). Every place that depends on an answer names the question.

## Goal

Orders become part of the shared collection: an order has a shop, a date, a link and a number, and contains volumes of any series. Ordering a volume sets it to `Ordered`, receiving it also marks its order item as delivered, and cancelling an item puts the volume back on the wishlist unless it is still ordered elsewhere. The volume page and the bulk edit already send `SetVolumeStatus(Received)`, so receiving a volume there completes its order item too. There is no new UI: the order pages are #25 and #26. This issue delivers the entities, the commands, the change feed and the client data layer they build on.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| All rules from section 7.1 are covered by tests: adding an item sets `Ordered` | `OrderCommandHandler.CreateAsync` / `AddItemAsync`, `CommandProjection` | `OrderProjectionTests.OrderingSetsVolumesToOrdered`, `OrderCommandApiTests.OrderAcrossThreeSeriesSetsVolumesToOrdered` |
| ... receiving sets `Received`, `ReceivedAt`, and `DeliveredAt` on the open item | `VolumeCommandHandler` (both `MarkVolumeReceived` and `SetVolumeStatus`), `CommandProjection` | `OrderProjectionTests.ReceivingDeliversOpenItem`, `OrderCommandApiTests.ReceivingDeliversOpenItem` |
| ... cancelling resets to `Wishlist` unless another open item exists | `OrderItemRules.GetStatusAfterCancellation`, handler, projection | `OrderItemRulesTests`, `OrderProjectionTests.Cancelling*`, `OrderCommandApiTests.Cancelling*` |
| ... `ReceivedAt` is kept or cleared with the status | exists: `VolumeReceipt` | exists: `VolumeReceiptTests`, `StatusChangeMaintainsReceivedAt` (both projects) |
| ... a volume is missing if `NotOwned` or `Wishlist` | exists | exists: `SeriesFilterTests.MissingVolumesAreFound` |
| ... pre-ordered is derived | not here: #27 implements it and lists its tests (see Notes) | #27 |
| A volume can be received without an order | `MarkVolumeReceivedCommand` does not require an item | `OrderProjectionTests.VolumeIsReceivedWithoutOrder`, `OrderCommandApiTests.VolumeIsReceivedWithoutOrder` |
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
- `OrderLimits`: `ShopLength` 200, `UrlLength` 2048, `OrderNumberLength` 100, `PricePrecision` 10, `PriceScale` 2, `MaxPrice` 99,999,999.99.
- `OrderItemRules`, static and used by both server and client like `VolumeReceipt`:
  - `bool IsOpen(bool isCancelled, DateTimeOffset? deliveredAt)`: neither cancelled nor delivered.
  - `VolumeStatus GetStatusAfterCancellation(VolumeStatus status, bool hasOtherOpenItem)`: `Ordered` without another open item becomes `Wishlist`; every other status stays.

### Shared (`Features/Sync`)

- `SyncCommand`: six `JsonDerivedType` entries, named like the type without `Command`.
- `SyncChangesResponse`: `Orders` and `OrderItems`, both `required`.
- `SyncCommandError`: `VolumeReceived` (Q4, the volume to order is already received) and `OrderItemDelivered` (the item to cancel is already delivered).
- `SyncCommandValidator`:
  - `Shop` is a required text, `OrderNumber` an optional one.
  - `Url` is missing (Q1), or an absolute `http`/`https` URL within the limit and without NUL. Other schemes are refused because #25 renders the value as a link, so `javascript:` must never be stored.
  - `Price` follows the rules of the list price; generalize `IsListPriceValid` instead of copying it.
  - `OrderId` and `VolumeId` are not empty.
  - `Items` is not null, not empty, holds no null entry, no empty `Id` or `VolumeId`, no repeated `Id`, and valid prices. The deserializer accepts null for the list and its entries.
  - `CancelOrderItemCommand` and `MarkVolumeReceivedCommand` carry no values and are valid.

### Server

- `Features/Orders/OrderCommandHandler`, same shape as `VolumeCommandHandler`:
  - **Create:** checks everything before it adds anything. `AlreadyExists` if the order ID or an item ID exists, including tombstones; `Unavailable(volume)` for an unknown or deleted volume; `VolumeReceived` for a received one (Q4). Then adds the order and its items and sets every volume to `Ordered`.
  - **Update:** replaces the order values.
  - **AddItem:** same checks for one item, plus `Unavailable(order)`.
  - **UpdateItem:** replaces price and expected delivery date, also on a cancelled or delivered item, so a price can be corrected later.
  - **CancelItem:** an already cancelled item returns `Applied` and changes nothing, in particular not the volume, which may have a new status since. A delivered item is rejected with `OrderItemDelivered`. Otherwise it sets `IsCancelled` and the volume status from `GetStatusAfterCancellation`.
- `Features/Orders/OrderItemUpdater` (scoped, on the same context) holds what the other handlers need; it only changes tracked entities and never saves:
  - `DeliverOpenItemAsync(volumeId, deliveredAt, ...)`: the open item that was added first, that is, the smallest `Id` (UUID v7), gets `DeliveredAt` (Q5). No open item: no effect.
  - `ReopenItemAsync(volumeId, receivedAt, ...)`: clears `DeliveredAt` of the item whose `DeliveredAt` equals the volume's `ReceivedAt` (Q3). Both columns get the same instant in the same save, so they stay equal after PostgreSQL rounds them.
  - `RemoveItemsAsync(volumeIds, ...)`: tombstones the items of deleted volumes (Q2).
  - Load the items of the volume and filter them in memory with `OrderItemRules.IsOpen`, so the rule exists once.
- `VolumeCommandHandler`: `MarkReceivedAsync` and `SetStatusAsync` share one private method that takes the new status. It reads the clock once and uses that instant for `ReceivedAt` and `DeliveredAt`.
  - Entering `Received` from another status delivers the open item. Setting `Received` again changes nothing, so two people scanning the same book do not deliver a second order.
  - `Received` to `Ordered` reopens the item (Q3). Capture the old `ReceivedAt` before it is cleared.
  - Every other status change leaves the items alone (Q3).
- `DeleteAsync` of the volume, edition and series handlers calls `RemoveItemsAsync` for the volumes it deletes (Q2). The order itself stays.
- `SyncCommandExecutor`: new handler dependency and six cases. `SyncExtensions`: register both new classes. `SyncDtoMapper`: two overloads. `ChangeFeedService`: read both tables in the same snapshot **and include them in the cursor maximum**; correct its remarks.

### Data (`src/Tsundoku.Data`)

- Entities `Order` and `OrderItem` derive from `EntityBase`; `OrderConfiguration` and `OrderItemConfiguration` set lengths, precision and the foreign keys without navigation properties, as `VolumeConfiguration` does. `DbSet` properties `Orders` and `OrderItems`.

### Client (`src/Tsundoku.Client/Features/Sync`)

- `CollectionState`: `Orders` and `OrderItems`, in **both** constructors; the copy constructor builds the view.
- `CollectionStore`: `ApplyChanges` takes over both lists. Queries `GetOrders()`, `FindOrder(id)` and `GetOrderItems(orderId)` (ordered by ID). #25 and #28 add further queries with their consumer.
- `CommandProjection`: a further `ApplyToOrder` method next to `ApplyToVolume`, with the same rules as the server:
  - A command the server would reject because of the state has no effect at all; `CreateOrder` is all or nothing.
  - `dispatchedAt` is used for both `ReceivedAt` and `DeliveredAt`.
  - Each entity is changed at most once per command through `Change`, so its version rises by one as on the server. Otherwise the next command would be reported as a conflict.
  - `SetVolumeStatus` and `MarkVolumeReceived` share one method; deleting a volume, edition or series also deletes the order items (Q2).
- No page changes. The pages report any unknown rejection generically, and none of the commands they send can get a new error.

## Data and migrations

Migration `AddOrders`:

| Table | Columns besides the common fields |
|---|---|
| `orders` | `shop` varchar(200), `order_date` date, `url` varchar(2048) null, `order_number` varchar(100) null |
| `order_items` | `order_id` FK, `volume_id` FK, `price` numeric(10,2) null, `expected_delivery_date` date null, `is_cancelled` boolean, `delivered_at` timestamptz null |

- `url`, `price` and `expected_delivery_date` are nullable depending on Q1.
- Add `CreateChangeSequenceTrigger("orders")` and `("order_items")` in `Up`, and `DropChangeSequenceTrigger` for both at the start of `Down`, by hand.
- Indexes: `change_sequence` on both tables, `order_id` and `volume_id`, all created by convention. No unique index: 7.1 allows several open items per volume.
- Format the migration with `reihitsu-format`.

## Localization and configuration

_None._ No text is shown and no setting is needed.

## Concept and documentation

`docs/concept.md`:

- 6.1: the lock rule for code that "reads and then changes series, editions or volumes" also names orders and order items.
- 6.2: mark `Url`, `Price` and `ExpectedDeliveryDate` as optional (Q1), and `DeliveredAt` as optional (empty until delivery). State that an order has at least one item when it is created, that `Url` is an `http` or `https` address, and that deleting a volume tombstones its order items (Q2).
- 7.1: define an open order item (neither cancelled nor delivered) and add the answers to Q3, Q4 and Q5. State that cancelling only resets a volume that is `Ordered`, and that a delivered item cannot be cancelled.
- 9: the feed also contains orders and order items; add the new commands to the examples; the deletion rule also covers orders and order items.

`docs/architecture.md`, section on the client data layer: name `Features/Orders` among the handlers, orders and order items in the pull, and the coupling (`OrderItemUpdater` on the server, `CommandProjection` on the client, shared `OrderItemRules`).

## Tests

Docker is not available in the sandbox (`docker info` fails), so the integration tests run only in CI. The unit tests below therefore cover every rule on their own.

**`tests/Tsundoku.Client.Tests`** (unit tests; tests of shared code live here too)

- `Features/Orders/OrderItemRulesTests` (new): `IsOpen` for open, cancelled and delivered; `GetStatusAfterCancellation` for all four statuses, with and without another open item.
- `Features/Sync/OrderProjectionTests` (new):
  - `OrderingSetsVolumesToOrdered`: create with volumes of three series, and add; versions rise by one.
  - `ReceivingDeliversOpenItem`: for both commands; `DeliveredAt` equals `ReceivedAt`; a cancelled item stays untouched.
  - `VolumeIsReceivedWithoutOrder`.
  - `ReceivingDeliversOnlyFirstOpenItem` and `ReceivingAgainChangesNothing` (Q5).
  - `CancellingResetsVolumeToWishlist`, `CancellingKeepsVolumeWithOtherOpenItem`, `CancellingKeepsReceivedVolume`, `CancellingAgainKeepsNewStatus`, `DeliveredItemCannotBeCancelled`.
  - `UndoingReceiptReopensItem`, and that other status changes leave the items alone (Q3).
  - `OrderWithUnavailableVolumeHasNoEffect`: one unknown, deleted or received volume (Q4) stops the whole order.
  - `DeletingVolumeDeletesOrderItems`: through volume, edition and series; the order stays (Q2).
  - Updating an order and an item replaces every value.
- `Features/Sync/CommandProjectionTests`: `AssertNoEffect` also compares `Orders` and `OrderItems`, otherwise it proves nothing for the new commands. `CommandsForUnavailableEntitiesHaveNoEffect` excludes the two new creating commands.
- `Features/Sync/SyncCommandValidatorTests`: required shop, optional values, text lengths, prices, URL schemes (`http` and `https` valid; `javascript:`, relative and malformed invalid), empty identifiers, and `Items` null, empty, with a null entry and with a repeated ID.
- `Features/Sync/SyncCommandSerializationTests.EveryCommandTypeSurvivesRoundTrip`: a record compares its list by reference, so `Assert.Equal` fails for `CreateOrderCommand`. Compare the type and use `Assert.Equivalent(..., strict: true)`, which still checks every value.
- `Features/Sync/CollectionStoreTests`: orders and items are added, replaced, hidden when deleted, and returned by the queries.
- `Features/Sync/SyncTestData` and `CollectionServerStub`: the new commands, DTOs, `CreateChanges`, `Store` and `StubChanges`.

**`tests/Tsundoku.Server.Tests`** (integration unless noted)

- `Features/Sync/OrderCommandApiTests : SyncApiTestBase` (new): the same rules against the API with the names in the table above, and in addition: every value is stored and returned; a rejected `CreateOrder` stores nothing and changes no volume; `NotFound`, `Deleted`, `AlreadyExists`, `VolumeReceived` and `OrderItemDelivered`; deleting a volume, edition or series tombstones the items.
- `Features/Sync/ClientSynchronizationTests`: one client orders, receives and cancels; after a pull both stores hold the same orders, items and volumes, without a conflict. This proves that projection and server agree on versions.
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

**Q1. Which values of an order can be empty?** The concept marks only `OrderNumber` as optional. #26 fills the price from the list price and the delivery date from the release date, and both can be unknown.
- A: the link, the price and the expected delivery date can be empty too; shop and order date are required. An order by phone, or a pre-order without a date, can be entered. An order total then only counts known prices, and there is no overdue reminder without a date.
- B: as in the concept, all three are required. Totals and reminders are complete, but the user has to invent a value when it is unknown.
- Recommendation: **A**.

**Q2. What happens to the order items when their volume is deleted, alone or with its edition or series?**
- A: they are deleted with it. The order stays, but no longer lists the volume, and its price is gone from the order total.
- B: they are kept. The total stays correct, but the order shows an item without a volume, and an undelivered one keeps the order open until it is cancelled.
- Recommendation: **A**. It matches how a deleted edition takes its volumes along, and deleting is meant for wrong entries.

**Q3. Does changing the status by hand affect the order item?** The concept only defines this for `Received`.
- A: never. After `Received` was set by mistake and corrected to `Ordered`, the order still shows the item as delivered, and a later receipt does not update it.
- B: only `Received` back to `Ordered` reopens the item that this receipt completed. Setting an ordered volume to `Wishlist` or `NotOwned` leaves the item open; cancelling remains its own action.
- C: like B, but setting an ordered volume to `Wishlist` or `NotOwned` also cancels its open items. A mistaken tap or bulk change then cancels items, and that cannot be undone.
- Recommendation: **B**. It corrects a mistaken tap or scan and loses nothing.

**Q4. Can a volume that is already received be added to an order?** Taken literally, 7.1 sets it to `Ordered`.
- A: no, the command is rejected, and an order that contains such a volume is not created. The date of receipt is never lost by accident; #26 does not offer received volumes anyway. A past order cannot be recorded for volumes already in the collection.
- B: yes, it becomes `Ordered` and loses its date of receipt.
- Recommendation: **A**.

**Q5. A volume is ordered twice and then received. Which item counts as delivered?**
- A: the one that was added first. The other stays open until the user cancels it, and the volume stays `Received`.
- B: all open items. Nothing has to be tidied up, but an order shows a delivery that never arrived.
- Recommendation: **A**.

## Notes

- `#15` and `#18` are closed; the issue has no comments. The prompt carried no intended solution.
- "All rules from section 7.1" includes the pre-order derivation. #27 depends on this issue and has that rule and its unit tests as its scope, so this plan leaves it there.
- "A volume can be received without an order" already holds through `SetVolumeStatus`. The plan keeps it and proves it for the new command.
- Setting `Ordered` by hand without an order stays possible: section 10 lets the pages set any status.
- Cancelling an open item never takes a volume out of `Received`. Read literally, 7.1 would put a volume that was ordered twice and has arrived on the wishlist when the second order is cancelled. The plan records the clarification in the concept.
- The same volume can appear twice in one order: no rule forbids it, and Q5 covers its receipt.
- An app that is still open during the update ignores the new lists. The store is in memory, so the reload after the update loads everything from cursor 0.

## Revision

_N/A._

## Follow-up candidates

- **Delete an order.** There is no way to remove an order entered by mistake; cancelling all items leaves it in the list as completed. #25 lists "edit order; cancel item" only. Needs a `DeleteOrder` command and a rule for the volumes of its open items.
- **Deletion questions do not mention orders** (only with Q2 = A). `VolumeDetail.DeleteQuestion`, `SeriesDetail.DeleteEditionQuestion` and `SeriesDetail.DeleteSeriesQuestion` in `SharedResources` do not say that order items are deleted too. This matters once orders can be created in the app (#26).
