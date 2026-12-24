Role: implementer
Commit: 7836d9c6d4b702ae9ad09309ed2eb854dc61e227
Verdict: done

Implements `04-planner.md` with the decisions of `00-lead.md` (findings 7 and 8 of `05-plan-reviewer.md`).

## #25

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Orders/OrderOverview.cs`, `OrderOverviewEntry.cs`, `OrderState.cs` | Counts, total and completed state of an order, used by list and page | Completed when all items are delivered or cancelled |
| `.../Orders/OrderListPage.razor(.cs)`, `OrderFilter.cs` | List with filter (starts with open orders, survives leaving the page) | Scope: list |
| `.../Orders/OrderDetailPage.razor(.cs)`, `OrderDetailEditor.cs`, `OrderDetailProblem.cs`, `OrderItemEntry.razor(.cs)`, `OrderItemStatus.razor(.cs)` | Page of an order with items, states and shop link | Scope: detail |
| `.../Orders/OrderForm.razor(.cs)`, `OrderInput.cs`, `OrderItemForm.razor(.cs)`, `OrderItemInput.cs`, `OrderCommands.cs` | Editing the order and an item | Scope: detail |
| `.../Orders/CancelOrderItemConfirmation.razor(.cs)` | Confirmation, then the existing `CancelOrderItemCommand` | Cancelling follows section 7.1 |
| `.../Orders/VolumeOrderHistory.razor(.cs)`, `Features/Volumes/VolumeDetailPage.razor(.cs)` | Order history as last section | Scope: order history |
| `src/Tsundoku.Shared/Features/Orders/OrderUrl.cs`, `Features/Sync/SyncCommandValidator.cs` | Address rule extracted, behavior unchanged | Scope: detail |
| `Components/ValueText.cs`, `Features/Volumes/VolumeText.cs`, `VolumeInput.cs` | Placeholder, number and price helpers moved out of `VolumeDetailPage` and `VolumeInput` | Scope: detail |
| `Features/Sync/CollectionStore.cs` | `GetOrderItemsOfVolume`; the existing `GetOrderItems()` is reused | Scope: order history |
| `Components/Icon.razor`, `IconName.cs`, `Program.cs`, `wwwroot/css/app.css` | Icon `Cancelled`, registration of `OrderFilter`, styles | Scope |
| `SharedResources.resx`, `SharedResources.de.resx` | The 34 keys of the plan | Texts in `en` and `de` |
| `docs/concept.md` 7.1 and 10, `docs/architecture.md` | Completed orders, total, order pages, order history, `OrderDetailPage` | Documentation |

### Deviations from the plan
- `OrderItemEntry` injects `CollectionStore` to find volume, edition and series, instead of receiving them; it only reads.
- `GetControls` of `OrderDetailPage` also contains whether the order has an address, because the shop link moves the buttons below it.
- An order in which no price is known shows "– (prices missing)", so the note appears whenever a price is missing. The plan only names the "–".
- The address field has the type `text` with `inputmode="url"` and no `maxlength`: the browser would otherwise report in its own language or cut off a pasted address. An address that is too long gets the message of `OrderFields.UrlInvalid`.
- `docs/architecture.md`: the sentence about aggregating pages now also covers `OrderOverview`.

### Tests
New: `ValueTextTests`, `OrderUrlTests`, `OrderOverviewTests`, `OrderFilterTests`, `OrderListPageTests`, `OrderDetailPageTests`, `OrderInputTests`, `OrderItemInputTests`, `CollectionStoreTests.OrderItemsOfVolumeAreFound`, `VolumeDetailPageTests.OrderHistoryIsShown` and `OrderHistoryIsLeftOutWithoutOrders`, `SharedResourcesTests.EveryOrderStateHasText`. Beyond the plan: `OrderDetailPageTests.ChangeOfOtherItemLocksCommands`.
Unchanged and passing: `VolumeInputTests`, `SyncCommandValidatorTests`, `PageTests`, the earlier tests of `VolumeDetailPageTests`.

### Repairs
_N/A._

### Follow-up candidates
_None_ besides those in `04-planner.md`.

## #27

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Volumes/VolumePreOrder.cs` | The rule | Switch on the release date |
| `src/Tsundoku.Client/Features/Sync/CollectionCalendar.cs`, `CollectionStore.cs`, `Program.cs` | Current date in the configured time zone; `CollectionStore.TimeZone` | Switch on the release date; configured time zone |
| `SyncChangesResponse.cs`, `ChangeFeedService.cs`, `GeneralOptions.cs` | Every response of the feed carries the time zone; documentation comments updated | Configured time zone |
| `Icon.razor`, `IconName.cs`, `VolumeStatusIcon.razor.cs`, `VolumeTile.razor(.cs)`, `VolumeDetailPage.razor(.cs)`; `OrderItemStatus` of #25 | Text and icon "Pre-ordered" | Badge in grid, volume page and order items |
| `SharedResources.resx`, `SharedResources.de.resx` | `VolumeStatus.PreOrdered` | Texts in `en` and `de` |
| `docs/concept.md` 6.2, 7.1, 9 and 10, `docs/architecture.md` | Time zone in the feed, derivation, display | Documentation |

### Deviations from the plan
_None._

### Tests
New: `VolumePreOrderTests`, `CollectionCalendarTests`, `VolumeTileTests.PreOrderedVolumeHasOwnTextAndIcon` and `PreOrderEndsOnReleaseDate`, `VolumeDetailPageTests.PreOrderedVolumeIsMarked`, `SeriesDetailPageTests.PreOrderedVolumeIsMarked`, `CollectionStoreTests.TimeZoneIsTakenOver`, `ChangeFeedApiTests.TimeZoneIsReturned` (integration, not run).
Changed: `ChangeFeedApiTests.UsersAndCoverImagesAreNotReturned` (exact list with `timeZone`) and `ChangeFeedServiceTests.FeedReadsOneSnapshot` (options passed to the constructor), both integration and not run; `SyncTestData.CreateChangesInTimeZone`.

### Repairs
_N/A._

### Follow-up candidates
_None_ besides those in `04-planner.md`.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 410 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 729 passed, `Tsundoku.Server.Tests` 235 passed, none failed or skipped.
- Not run: all tests with `Category=Integration`, because Docker is not available (`docker info` fails). The new and changed ones compile; their assertions were only checked by reading.
- Not checked: the look of the new pages in a browser. The styles are only covered by reading.

### Notes
- The tests were written together with the code and not run against the state before it.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
