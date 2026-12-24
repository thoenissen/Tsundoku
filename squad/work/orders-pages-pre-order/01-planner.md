Role: planner
Commit: 65f5608fa0bff56021b5e38fd86bdf9906a0bd92
Verdict: #25: open questions; #27: plan ready

The plan assumes the recommended answer of every open question. Parts that depend on an answer are marked with (Q1) to (Q3).

Implement #27 before #25: the order pages show the pre-order state.

## #25

### Goal
`/orders` stops being a placeholder and lists all orders with shop, date, total and delivery progress, filtered by open and completed. `/orders/{id}` shows an order with its items, opens the order at the shop, and lets the user edit the order, edit an item (Q1) and cancel an item, which puts the volume back on the wishlist according to section 7.1. The page of a volume shows the orders the volume was part of.

### Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| An order is completed when all items are delivered or cancelled | `OrderOverviewEntry.IsCompleted`, based on `OrderItemRules.IsOpen` | `OrderOverviewTests.OrderIsCompletedWithoutOpenItems`; `OrderListPageTests.FilterSeparatesOpenAndCompletedOrders` |
| Cancelling an item updates the volume status according to section 7.1 | `OrderDetailPage` sends the existing `CancelOrderItemCommand`; the coupling already exists on the server and in `CommandProjection` | `OrderDetailPageTests.CancelledItemPutsVolumeBackOnWishlist` and `CancelledItemKeepsVolumeOrderedElsewhere`. The rule itself is already covered by the `Cancelling...` tests in `OrderProjectionTests` and `OrderCommandApiTests` |
| Scope: list with filter, shop, date, total, item and delivered counts | `OrderListPage`, `OrderOverview`, `OrderFilter` | `OrderListPageTests`, `OrderOverviewTests`, `OrderFilterTests` |
| Scope: detail with items, state, edit order, cancel item, link to the shop | `OrderDetailPage` and its components | `OrderDetailPageTests`, `OrderInputTests` |
| Scope: order history on the volume page | `VolumeOrderHistory` | `VolumeDetailPageTests.OrderHistoryIsShown` |
| Code, comments and documentation are in English | All files | Review |
| Formatter, warnings, tests | Implementer and reviewer | Final check of the reviewer |
| Texts in `en` and `de` | *Localization and configuration* | `SharedResourcesTests` (existing, plus one test for `OrderState`) |

### Approach
No server change: the commands `UpdateOrder`, `UpdateOrderItem` and `CancelOrderItem`, their validation, handlers and projections exist.

**Shared**
- New `Features/Orders/OrderUrl.cs` with `static bool IsValid(string url)`. It takes over the scheme and length check of the private `SyncCommandValidator.IsUrlValid`, which then calls it (`url == null || OrderUrl.IsValid(url)`). Reason: the form has to show the error next to the field, and there must be one rule, as with `Isbn13.IsValid`. Keep the remark about script schemes.

**Client store** (`Features/Sync/CollectionStore.cs`)
- `GetOrderItems()`: items of all orders. The list groups them once instead of querying per order (see *Client data layer* in `docs/architecture.md`).
- `GetOrderItemsOfVolume(Guid volumeId)`: items of a volume, ordered by `Id`.

**List** (`Features/Orders`)
- `OrderOverviewEntry`: `Order`, `ItemCount`, `DeliveredCount`, `CancelledCount`, `TotalPrice` (`decimal?`), `HasMissingPrice`, `IsCompleted`.
- `OrderOverview` (static, modelled on `SeriesOverview`): `Create(CollectionStore store)` returns all entries, newest `OrderDate` first, then `Id` descending. `CreateEntry(OrderDto order, IReadOnlyList<OrderItemDto> items)` is also used by the detail page, so both pages show the same numbers.
  - `ItemCount` counts the items that are not cancelled, so a completed order reads "2 of 2 delivered". Cancelled items are counted separately and only shown if there are any.
  - (Q2) `TotalPrice` sums the known prices of the items that are not cancelled. `HasMissingPrice` is true if one of these has no price. `TotalPrice` is `null` if there are such items but none has a price; it is shown as "–". Without any such item it is 0.
  - An order without items, which exists after its volumes were deleted (concept 6.2), is completed: nothing is outstanding.
- `OrderState` (enum `Open`, `Completed`) and `OrderFilter` (scoped service, modelled on `SeriesFilter`): `OrderState? State` with the initial value `Open` (Q3), `Matches(OrderOverviewEntry)`. As a service it survives opening an order and going back, like the filter of the collection. Register it in `Program.cs` and in `tests/.../ClientTestContext.cs`.
- `OrderListPage.razor` and new `.razor.cs`: structure of `SeriesListPage` (load failure with reload, loading indicator, empty text, filter, no matches, `Store.Changed`, `IDisposable`). The filter is a `<select id="orders-state">` with all, open and completed. Each entry is one link to `orders/{id}` with shop, date, total, "x of y delivered" and, if there are any, "x cancelled".
- No button that creates an order: `/orders/new` is still a placeholder and belongs to #26.

**Detail** (`Features/Orders`)
- `OrderDetailPage` derives from `CollectionPage` and follows `VolumeDetailPage` and `SeriesDetailPage`: load failure, loading, not found with a link back to `orders`, `<fieldset disabled>`, problem bar with retry, `StartVisit(Id)` in `OnParametersSet`. All commands are sent by the page; its components only raise events.
  - Heading: the shop. While loading or if the order is unknown: `Pages.Order` (`PageTests` expects "Order").
  - Values (`dl.volume-values`): order date, order number, state, total, delivered count. Missing values are shown as "–".
  - Link to the shop only if `Url` is set, with `target="_blank" rel="noopener noreferrer"` as for the AniList link.
  - Items in the order of their creation.
- `OrderDetailEditor` (`None`, `EditOrder`, `EditItem` (Q1), `CancelItem`) with the item ID in a field, and `OrderDetailProblem` (`None`, `NotSaved`, `Unconfirmed`). `OrderItemDelivered` needs no text of its own: `NotSaved` is shown and the pull after the rejection shows the item as delivered.
  - `GetOpenEditor()` returns `None` if the item no longer exists, or if `CancelItem` is open and the item is no longer open (delivered or cancelled by someone else in the meantime).
  - `GetControls()` has to contain the ID, the load states, whether the order exists, `GetOpenEditor()`, the item ID, the problem, and the IDs of the items with their open state in a form that compares by value (for example a joined string). Otherwise the cancel button of another item can move under the finger without the double tap lock.
- `OrderItemEntry.razor`: one item with cover, series (title), edition and volume, linked to `volumes/{id}`; price, expected delivery, state; its actions, or its open form in their place. "Edit item" (Q1) is offered for every item, because section 6.2 and `UpdateOrderItemCommand` allow it for delivered and cancelled ones; "Cancel item" only for open ones. Tolerate a missing volume, edition or series.
- `OrderItemStatus.razor`: icon and text of the state of an item, used by the detail page and the order history. In this order: cancelled, delivered, pre-ordered (item open and `CollectionCalendar.IsPreOrdered(volume)`), otherwise ordered. So a cancelled item never shows as pre-ordered because the volume was ordered again elsewhere. Add `IconName.Cancelled` (circle with a cross) and its path in `Icon.razor`; reuse the `Received`, `Orders` and `PreOrdered` icons.
- `CancelOrderItemConfirmation.razor`: asks before cancelling, because it cannot be undone in the app. This matches the confirmations of the deletions. The dismissing button is called "Keep item": "Cancel" next to "Cancel item" would be ambiguous.
- `OrderForm.razor` with `OrderInput` (`Shop`, `OrderDate` as `DateOnly?`, `Url`, `OrderNumber`): validation per field after the first submit, text trimmed, blank becomes `null`. It keeps the order it was opened with, so that `BaseVersion` belongs to the values shown (as in `VolumeForm`). #26 can reuse both.
- (Q1) `OrderItemForm.razor` with `OrderItemInput` (`Price`, `ExpectedDeliveryDate`). The price is parsed like the list price: move `ParseDecimal` and the price check of `VolumeInput` to `VolumeText.ParseNumber(string?)` and `VolumeText.ParsePrice(string?)`, and let `VolumeInput` call them.
- `OrderCommands` (static, like `VolumeCommands`): `Update`, `UpdateItem` (Q1), `CancelItem`.

**Volume page** (`Features/Volumes/VolumeDetailPage`)
- New component `Features/Orders/VolumeOrderHistory.razor`, given the volume and its items with their orders, newest order first. Each entry links to `orders/{id}` and shows shop, order date, price and `OrderItemStatus`.
- It is the last section, below the actions and outside the `<fieldset>`, so it moves no button and needs no change of `GetControls`. It is left out if the volume was never ordered.

**Styles** (`wwwroot/css/app.css`): classes for the order list and the items; add them to the existing rules of `.series-list` where the look is the same. No inline styles (Content Security Policy).

### Data and migrations
_None._

### Localization and configuration
No settings. New keys, `en` / `de`:

| Key | en | de |
|---|---|---|
| `OrderState.Open` | Open | Offen |
| `OrderState.Completed` | Completed | Abgeschlossen |
| `Orders.State` | Status | Status |
| `Orders.AllStates` | All orders | Alle Bestellungen |
| `Orders.Empty` | There are no orders yet. | Es gibt noch keine Bestellungen. |
| `Orders.NoMatches` | No order matches the filter. | Keine Bestellung entspricht dem Filter. |
| `Orders.Delivered` | {0} of {1} delivered | {0} von {1} geliefert |
| `Orders.Cancelled` | {0} cancelled | {0} storniert |
| `Orders.Total` | Total: {0} | Gesamt: {0} |
| `Orders.IncompleteTotal` | {0} (prices missing) | {0} (Preise fehlen) |
| `OrderFields.Shop` | Shop | Shop |
| `OrderFields.ShopInvalid` | Enter a shop with at most {0} characters. | Gib einen Shop mit höchstens {0} Zeichen ein. |
| `OrderFields.OrderDate` | Order date | Bestelldatum |
| `OrderFields.OrderDateInvalid` | Enter the order date. | Gib das Bestelldatum ein. |
| `OrderFields.Url` | Link to the order | Link zur Bestellung |
| `OrderFields.UrlInvalid` | Enter an address that starts with http:// or https://. | Gib eine Adresse ein, die mit http:// oder https:// beginnt. |
| `OrderFields.OrderNumber` | Order number | Bestellnummer |
| `OrderFields.OrderNumberInvalid` | Enter an order number with at most {0} characters. | Gib eine Bestellnummer mit höchstens {0} Zeichen ein. |
| `OrderFields.Total` | Total | Gesamt |
| `OrderFields.Items` | Items | Positionen |
| `OrderItemFields.Price` | Price (€) | Preis (€) |
| `OrderItemFields.ExpectedDeliveryDate` | Expected delivery | Voraussichtliche Lieferung |
| `OrderItemState.Delivered` | Delivered | Geliefert |
| `OrderItemState.Cancelled` | Cancelled | Storniert |
| `OrderDetail.NotFound` | This order does not exist. | Diese Bestellung existiert nicht. |
| `OrderDetail.BackToOrders` | Back to the orders | Zurück zu den Bestellungen |
| `OrderDetail.OpenShop` | Open order at the shop | Bestellung im Shop öffnen |
| `OrderDetail.NoItems` | This order has no items. | Diese Bestellung hat keine Positionen. |
| `OrderDetail.Edit` | Edit order | Bestellung bearbeiten |
| `OrderDetail.EditItem` (Q1) | Edit item | Position bearbeiten |
| `OrderDetail.CancelItem` | Cancel item | Position stornieren |
| `OrderDetail.KeepItem` | Keep item | Position behalten |
| `OrderDetail.CancelItemQuestion` | Cancel "{0}"? This cannot be undone. An ordered volume goes back to the wishlist unless it is still open in another order. | „{0}“ stornieren? Das kann nicht rückgängig gemacht werden. Ein bestellter Band kommt zurück auf die Wunschliste, außer er ist in einer anderen Bestellung noch offen. |
| `VolumeDetail.OrderHistory` | Order history | Bestellverlauf |

Reused: `VolumeStatus.Ordered`, `VolumeStatus.PreOrdered` (#27), `VolumeFields.ListPriceInvalid` (names no field), `VolumeDetail.Title`, `SeriesDetail.NotSaved`, `SeriesDetail.Unconfirmed`, `Collection.LoadFailed`, `Common.*`. `SharedResourcesTests.KeysUsedInComponentsExist` only finds literals directly inside `L["..."]`, so do not choose between keys inside the brackets.

### Concept and documentation
- `docs/concept.md` 7.1: an order is completed when all its items are delivered or cancelled, so also without items; (Q2) the total is the sum of the known prices of the items that are not cancelled.
- `docs/concept.md` 10: split the row `/orders`, `/orders/new`, `/orders/{id}`. Describe the list (values, filter, (Q3) default, kept until reload) and the detail page (values, link, edit order, (Q1) edit item, cancel after a confirmation, locked buttons). `/orders/new` keeps "volumes from multiple series per order". Row `/volumes/{id}`: the order history shows shop, date, price and state of each order.
- `docs/architecture.md`, *Client data layer*: add `OrderDetailPage` to the pages derived from `CollectionPage`.

### Tests
All in `tests/Tsundoku.Client.Tests`; none needs Docker.

- `Features/Orders/OrderOverviewTests`: completed for all delivered, all cancelled, mixed and no items, open with one open item; counts; total with cancelled items, some and all prices missing; sort order.
- `Features/Orders/OrderFilterTests`: default, all, open, completed.
- `Features/Orders/OrderListPageTests`: values and link of an entry; missing prices are marked; `FilterSeparatesOpenAndCompletedOrders`; filter survives a new rendering; empty collection and no matches; load failure offers reload; the page follows a change of the store.
- `Features/Orders/OrderDetailPageTests` (setup of `VolumeDetailPageTests`: `FakeTimeProvider`, `CollectionServerStub`):
  - values and items are shown; missing values are marked; the shop link has `href`, `target` and `rel`, and is absent without `Url`; unknown order; load failure
  - the order is edited (`UpdateOrderCommand` with all values and the version shown); invalid shop, date, address (`javascript:`, without scheme) and number are not sent
  - (Q1) an item is edited (`UpdateOrderItemCommand`); an invalid price is not sent
  - `CancelledItemPutsVolumeBackOnWishlist`: after the confirmation exactly one `CancelOrderItemCommand`; store shows `Wishlist` and the page "Cancelled"
  - `CancelledItemKeepsVolumeOrderedElsewhere`; keeping the item sends nothing
  - delivered and cancelled items offer no cancellation; the open confirmation disappears if the item is delivered in the meantime
  - a double tap does not cancel an item; rejected and unanswered changes are reported, the retry sends the same `CommandId`
  - the item states ordered, pre-ordered, delivered, cancelled; a cancelled item of a pre-ordered volume shows "Cancelled"
  - showing another order resets the page
- `Features/Orders/OrderInputTests` and (Q1) `OrderItemInputTests`: trimming, blank to `null`, limits, cultures `en` and `de` for the price.
- `Features/Volumes/VolumeDetailPageTests`: `OrderHistoryIsShown` (two orders, newest first, links, states) and no section without orders. `VolumeInputTests` stay unchanged and guard the moved parsing.
- `Features/Sync/CollectionStoreTests`: the two new queries, without deleted items.
- `Localization/SharedResourcesTests`: `EveryOrderStateHasText`.
- `Features/PageTests` stays unchanged and must pass.
- `Features/Orders/OrderUrlTests` for the extracted rule; the address cases of `SyncCommandValidatorTests` stay unchanged and must pass.

### Out of scope
- Creating an order and the button that opens the form: #26.
- Deleting an order: #91. Order items in the deletion confirmations: #92. Open orders filter of the collection: #81.
- Dates of the delivery: the issue asks for the state only.

### Open questions
**Q1: Can price and expected delivery date of an item be edited on the order page?** The issue lists "edit order; cancel item". The command `UpdateOrderItem` exists since #24, but no open issue gives it a user interface; #26 only sets the values on creation.
- a) Yes, a small form per item. A postponed delivery or a missing price can be corrected at any time.
- b) No. A wrong or outdated value stays; the only way out is to cancel the item and order the volume again.
- Recommendation: a). It is one small form, and the reminders for overdue deliveries (#45) depend on current dates.

**Q2: What does the total price of an order contain?** Prices are optional and items can be cancelled.
- a) Known prices of all items that are not cancelled, with the note "prices missing" if one is unknown. The total is what the user pays.
- b) Known prices of all items including cancelled ones. The total is what was ordered originally and does not change with a cancellation.
- Recommendation: a).

**Q3: What does the list show when it is opened?**
- a) Open orders; "All orders" and "Completed" can be selected.
- b) All orders; "Open" and "Completed" can be selected.
- Recommendation: a). Open orders are the ones that need attention, and the completed ones grow without limit.

### Notes
- Dependency #24 is closed. Until #26 is done, the app offers no way to create an order, so a user sees the empty text; orders only come from the API.
- The concept has no text on the content of the order pages, so the plan extends section 10 and contradicts nothing.
- An order item can be open although its volume is not `Ordered` (manual status change, section 7.1). It is then shown as "Ordered": this is the state of the item.

### Revision
_N/A._

### Follow-up candidates
- Add a volume to an existing order. `AddOrderItemCommand` exists on server and client, but no open issue gives it a user interface; it needs the volume picker of #26.

## #27

### Goal
An ordered volume that is not released yet appears as "Pre-ordered" with its own icon in the volume grid, on the page of the volume and in order items. On its release date it appears as "Ordered" without anyone changing it. The date is the one in the configured time zone, so all users see the same.

### Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| A volume switches from pre-ordered to ordered on its release date without data changes | `VolumePreOrder.IsPreOrdered` compares with today, `CollectionCalendar` derives today from clock and configured time zone at every rendering; nothing is stored | `VolumePreOrderTests`, `CollectionCalendarTests`, `VolumeTileTests.PreOrderEndsOnReleaseDate` (same volume, clock advanced) |
| Scope: configured time zone | `SyncChangesResponse.TimeZone`, `CollectionStore.TimeZone` | `CollectionCalendarTests`, `ChangeFeedApiTests.TimeZoneIsReturned` (integration) |
| Scope: badge in volume grid, volume detail and order items | `VolumeTile`, `VolumeDetailPage`, `OrderItemStatus` (#25) | `VolumeTileTests`, `VolumeDetailPageTests.PreOrderedVolumeIsMarked`, `OrderDetailPageTests` |
| English, formatter, warnings, `en` and `de` | As in #25 | As in #25 |

### Approach
**The rule** (`Tsundoku.Shared/Features/Volumes/VolumePreOrder.cs`, static, next to `VolumeReceipt`)
- `static bool IsPreOrdered(VolumeStatus status, DateOnly? releaseDate, DateOnly today)`: `Ordered` and `releaseDate > today`. False without a release date and on the release date itself.

**The time zone reaches the client with the change feed**
- The setting exists (`GeneralOptions.TimeZone`, default `Europe/Berlin`), but no API returns it. Using the zone of the browser instead would contradict the issue.
- `SyncChangesResponse` gets `required string TimeZone`. `ChangeFeedService` fills it from an injected `IOptionsMonitor<GeneralOptions>`, the way the server already reads these options. Every response carries it, also one without changes, so a changed setting arrives with the next pull although the cursor does not move.
- Chosen over `GET /api/account/me` because the value belongs to the collection, is refreshed with it, and can later be stored with it for offline use (#38).
- `CollectionStore` gets `string? TimeZone { get; private set; }`, set in `ApplyChanges`.

**The clock** (new `Tsundoku.Client/Features/Sync/CollectionCalendar.cs`, scoped; `CollectionStore` and `TimeProvider` injected)
- `DateOnly Today`: `TimeProvider.GetUtcNow()` in the zone of the store, resolved with `TimeZoneInfo.TryFindSystemTimeZoneById`. Falls back to `TimeProvider.LocalTimeZone` if the zone is missing or unknown, because the server does not validate the setting.
- `bool IsPreOrdered(VolumeDto volume)`.
- Register it in `Program.cs` and `ClientTestContext.cs`. It is no server access, so `DataAccessConventionTests` permits it.

**Display**
- "Pre-ordered" replaces "Ordered" as text and icon, because it is shown in the place of the status and the criterion speaks of switching from one to the other. The color of `Ordered` stays: the status is the same.
- New `IconName.PreOrdered` (calendar) with its path in `Icon.razor`. `VolumeStatusIcon` gets `[Parameter] bool IsPreOrdered`.
- `VolumeTile` injects `CollectionCalendar` and uses it for icon, hidden text and tooltip. No parameter through `EditionSection` needed.
- `VolumeDetailPage` uses it for icon and text in `.volume-status`.
- `VolumeStatusButtons` stay unchanged: pre-ordered cannot be selected, and the button "Ordered" stays pressed.

### Data and migrations
_None._ The state is derived.

### Localization and configuration
- `VolumeStatus.PreOrdered`: "Pre-ordered" / "Vorbestellt". It is not a member of the enum `VolumeStatus`.
- No new setting.

### Concept and documentation
- `docs/concept.md` 6.2: "`SystemSetting` is never synchronized to clients" gets the addition that only the value of the time zone is returned with the change feed.
- `docs/concept.md` 7.1: "in the future" means after today in the configured time zone; on the release date the volume is ordered. It is derived when displayed, not stored.
- `docs/concept.md` 9, *Pull*: the response also contains the configured time zone.
- `docs/concept.md` 10: volume grid, volume page and order items show pre-ordered instead of ordered.
- `docs/architecture.md`, *Client data layer*, *Path of a pull*: the time zone and `CollectionCalendar`.

### Tests
- `Tsundoku.Client.Tests/Features/Volumes/VolumePreOrderTests` (next to `VolumeReceiptTests`): theory over all four statuses; release date yesterday, today, tomorrow, missing.
- `Tsundoku.Client.Tests/Features/Sync/CollectionCalendarTests`: with the instant 2026-12-24T23:30Z, today is 2026-12-25 in `Europe/Berlin` and 2026-12-24 in `America/New_York`; a later response with another zone takes effect; an unknown zone and a store that is not loaded use the local zone.
- `Tsundoku.Client.Tests/Features/Volumes/VolumeTileTests`: a pre-ordered tile has text, tooltip and an icon that differs from all statuses, and keeps the class `volume-tile--ordered`; `PreOrderEndsOnReleaseDate`.
- `Tsundoku.Client.Tests/Features/Volumes/VolumeDetailPageTests`: `PreOrderedVolumeIsMarked`; the button "Ordered" is pressed.
- `Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests`: the grid shows a pre-ordered volume.
- `Tsundoku.Client.Tests/Features/Sync/CollectionStoreTests`: `TimeZone` is taken over, also from a response without entities.
- `Tsundoku.Server.Tests/Features/Sync/ChangeFeedApiTests` (`Category=Integration`): `TimeZoneIsReturned`: default first; after `SystemSettingsService.SetAsync(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo", ...)` the new value with an unchanged cursor.
- Adjust: `SyncTestData.CreateChanges` (new required property, optional parameter), `CollectionServerStub` if a page test sets a zone, and `ChangeFeedServiceTests` (constructor of `ChangeFeedService`).

### Out of scope
- Editing the time zone (#29), reminders (#44, #45), the check mode of the scanner (#36).

### Open questions
_None._

### Notes
- Dependency #24 is closed.
- `Europe/Berlin` and `Asia/Tokyo` are resolvable in the browser: the data is part of `dotnet.native.wasm` of the referenced runtime pack 11.0.1 (checked with `strings`), and the client project does not set `InvariantTimezone`.
- A page that stays open and untouched over midnight shows the old state until it renders again. No timer is planned: any action or change of the store renders the page, and #40 will pull when the app becomes visible.

### Revision
_N/A._

### Follow-up candidates
- `VolumeDetailPage.ReceivedOn` shows the date of receipt in the time zone of the browser, not the configured one; `VolumeDetailPageTests.DateOfReceiptIsShownInLocalTime` asserts this. Near midnight two users in different zones see different dates. The concept does not say which one applies.

## Whole run
- Docker is not available here (`docker info` fails), so the integration tests run in CI only. The only integration tests touched are `ChangeFeedApiTests` and `ChangeFeedServiceTests`.
- `dotnet restore src/Tsundoku.Client` was run to inspect the runtime pack. No build or test was run.
- The prompt and `00-lead.md` contained no intended solution, suspected cause or verdict.
