Role: planner
Commit: 546d33835df6b9422078fd227b5b59d1fe7c22cd
Verdict: open questions

## #81

### Goal

The collection overview (`/series`) gets a second checkbox next to "Only with missing volumes". When it is checked, only series with an open order are listed, that is, series with at least one volume that has an order item neither delivered nor cancelled. The checkbox works together with the search, the type, the language and the missing volumes filter, needs no server request, and keeps its state when the user opens a series and returns.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Filter "Has open orders" on `/series`, combinable with the search and the existing filters (scope) | `SeriesFilter.HasOpenOrders`, checkbox `#collection-open-orders` | `SeriesFilterTests.CriteriaAreCombined`, `MissingVolumesAndOpenOrdersAreCheckedSeparately`, `OpenOrdersOnlyRegardSelectedLanguage` |
| Open order = at least one volume with an item neither delivered nor cancelled (scope) | `SeriesOverview` joins the volumes with the open items (`OrderItemRules.IsOpen`) | `SeriesFilterTests.OpenOrdersAreFound`, `OpenOrdersDoNotDependOnVolumeStatus`; `SeriesOverviewTests.VolumesWithOpenOrderAreCounted` |
| Data from the client store only; works without server requests | New `CollectionStore.GetOrderItems()`; no new service is injected into the page | `SeriesListPageTests.SearchAndFiltersSendNoRequests` (asserts `Server.Requests` is empty); existing `DataAccessConventionTests` |
| Kept like the existing filters when the user opens a series and returns | State is in `SeriesFilter`, which is registered as scoped in `Program.cs` and outlives the page | `SeriesListPageTests.FilterIsKeptWhenPageIsReopened` |
| English code, comments, documentation | Implementer | Review |
| Formatter, warning-free build, tests | Implementer | `reihitsu-format --check`, build, tests |
| New UI texts in `en` and `de` | `Collection.OpenOrdersOnly` in both `.resx` files | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages` |

### Approach

The change follows the path of the existing missing volumes filter: store, `SeriesOverview`, `SeriesLanguageVolumes`, `SeriesFilter`, page. All paths are below `src/Tsundoku.Client/Features/`.

1. **`Sync/CollectionStore.cs`**: add `public IReadOnlyList<OrderItemDto> GetOrderItems()`, "Gets the items of all orders", in no particular order and without deleted items, directly before the existing `GetOrderItems(Guid orderId)`. This mirrors the pairs `GetEditions()`/`GetEditions(Guid)` and `GetVolumes()`/`GetVolumes(Guid)`. Calling `GetOrderItems(orderId)` for each order would scan all items once per order.
2. **`Series/SeriesLanguageVolumes.cs`**: add `public required int WithOpenOrder { get; init; }`, "Number of volumes with an open order item". A count per language matches the other properties of the record and supports either answer to question 1. Volumes are counted, not items.
3. **`Series/SeriesOverview.cs`**: in `Create`, read the items once, keep the open ones with `OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt)`, and collect their `VolumeId`s in a `HashSet<Guid>`. Pass the set to `CountVolumes`, which needs the volumes themselves and not only their statuses. Extend the `<remarks>` of `Create`, which names only editions and volumes.
   - The rule uses the order items and not `VolumeStatus.Ordered`: by concept 7.1, manual status changes leave order items as they are, so a volume can be `Ordered` without an item, or `Wishlist` with an open one.
   - The set is only matched against volumes that are not deleted, so items of deleted volumes cannot count.
4. **`Series/SeriesFilter.cs`**: add `public bool HasOpenOrders { get; set; }` and extend `MatchesVolumes`. Missing volumes and open orders must be checked **independently**: one language may have the missing volume and another one the open order. Adding `&& volumes.WithOpenOrder > 0` to the existing `Any` predicate would wrongly require both in the same language when no language is selected. Sketch, which also makes the early return unnecessary:

   ```csharp
   var selected = languages.Where(volumes => Language == null || volumes.Language == Language).ToList();

   return (Language == null || selected.Count > 0)
          && (HasMissingVolumes == false || selected.Exists(volumes => volumes.Missing > 0))
          && (HasOpenOrders == false || selected.Exists(volumes => volumes.WithOpenOrder > 0));
   ```

   This keeps the behavior of the existing filters. The sketch implements option A of question 1; for option B, the last line checks `languages` instead of `selected`. Update the summary of the method and document the language rule on the property as on `HasMissingVolumes`.
5. **`Series/SeriesListPage.razor`**: add a second `label.form__checkbox` after `collection-missing` with `id="collection-open-orders"`, `@bind="Filter.HasOpenOrders"` and `@L["Collection.OpenOrdersOnly"]`. The code-behind stays as it is: it already rebuilds the entries on `Store.Changed`, so new, cancelled and delivered items take effect at once.
6. **CSS**: no change. `.series-filter` is a one-column grid on phones and `repeat(auto-fit, minmax(12rem, 1fr))` on wider screens.

### Data and migrations

_None._

### Localization and configuration

One new key directly after `Collection.MissingOnly` in `src/Tsundoku.Shared/Localization/` (text subject to question 2):

| Key | `SharedResources.resx` | `SharedResources.de.resx` |
|---|---|---|
| `Collection.OpenOrdersOnly` | Only with open orders | Nur mit offenen Bestellungen |

### Concept and documentation

- `docs/concept.md`, section 10, row `/series`: the filter "has open orders" is already listed. Replace "With a selected language, the filter for missing volumes only regards this language." by "With a selected language, the filters for missing volumes and open orders only regard this language." For option B of question 1, state instead that the open orders filter regards all languages.
- `docs/concept.md`, section 7.1, bullet "An order item is **open** if ...": append "A series has open orders if at least one of its volumes has an open order item.", as the bullet on missing volumes does.
- `docs/architecture.md`: no change.

### Tests

All in `tests/Tsundoku.Client.Tests/Features/`. No integration test is needed, because server and database are not touched.

**`Sync/CollectionStoreTests`**
- `ChangesAddAndReplaceEntities`: `GetOrderItems()` returns the item.
- `DeletedEntitiesAreHidden`: `GetOrderItems()` is empty.

**`Series/SeriesOverviewTests`**
- New `VolumesWithOpenOrderAreCounted`: one series with a German and an English edition. German: a volume with two open items (counted once), a volume with a cancelled item only, a volume with a delivered item only. English: a volume with a cancelled and an open item. `WithOpenOrder` is 1 for each language.
- `DeletedEntitiesAreIgnored`: add a deleted order item for the remaining volume and an open item for the deleted volume; `WithOpenOrder` is 0.
- `VolumesAreCountedPerLanguage`, `EditionWithoutVolumesIsListed`: add `WithOpenOrder = 0` to the expected records. The first one contains an `Ordered` volume without an item, which must not count.

**`Series/SeriesFilterTests`** (the helper `CreateVolumes` gets an optional `int withOpenOrder = 0`)
- New theory `OpenOrdersAreFound(bool isCancelled, bool isDelivered, bool isMatch)`, through a `CollectionStore` and `SeriesOverview.Create` as `MissingVolumesAreFound` does: only (false, false) matches.
- New theory `OpenOrdersDoNotDependOnVolumeStatus`: an `Ordered` volume without an item does not match; a `Wishlist` volume with an open item matches.
- New `SeriesWithoutVolumesHasNoOpenOrders`: no match without editions and without open items.
- New `OpenOrdersOnlyRegardSelectedLanguage`: German without and English with an open order; matches with no language and with English, not with German. For option B, it matches with German as well, and the test is named accordingly.
- New `MissingVolumesAndOpenOrdersAreCheckedSeparately`: German has the missing volume, English the open order, both filters set. Matches with no language; for option A, matches neither with German nor with English.
- `CriteriaAreCombined`: add a `hasOpenOrders` parameter (false in the existing rows) and a row in which only this criterion fails.

**`Series/SeriesListPageTests`**
- `LoadCollection`: add an order with an open item for one additional `Ordered` volume each of Alpha and Beta, and update the summary. The open orders filter then yields Alpha and Beta, which differs from the result of every other filter, so a wrong binding is noticed. `Ordered` volumes are not missing, so the existing expectations stay valid.
- `SearchAndFiltersSendNoRequests`: checking `#collection-open-orders` lists Alpha and Beta, unchecking lists all three; no requests.
- `FilterIsKeptWhenPageIsReopened`: check `#collection-open-orders` as well; it is still checked after reopening, and the list is still Alpha.
- New `OpenOrdersFilterFollowsPendingCommands`: with the filter set and an open item for the only volume, the series is listed; after `Store.AddPending` with a `Received` status command, `NoMatches` is shown (`WaitForAssertion`, as in `ChangedStatusUpdatesCounts`).

### Out of scope

- Showing the number of open orders in the list entry, or linking to the orders. The issue only asks for the filter.

### Open questions

1. **Does a selected language restrict the open orders filter?** The concept defines this only for missing volumes; the issue says "at least one of its volumes" without mentioning the language. Example: only the English edition of a series has an open order, and the user selects German and the open orders filter.
   - **A (recommended):** the filter only regards the selected language, so the series is not listed. Both checkboxes behave the same, and "German + open orders" answers "which German volumes am I waiting for?".
   - **B:** the filter regards all languages, so the series is listed because it has a German edition and an open order somewhere. This is the literal reading of the issue, but the two checkboxes then behave differently.
2. **What is the label of the checkbox?** The issue names the filter "Has open orders"; the existing checkbox, which the concept calls "has missing volumes", is labelled "Only with missing volumes" / "Nur mit fehlenden Bänden".
   - **A (recommended):** "Only with open orders" / "Nur mit offenen Bestellungen", consistent with the existing checkbox.
   - **B:** "Has open orders" / "Hat offene Bestellungen", the literal text of the issue, but in a different style from the checkbox next to it.

### Notes

- Both dependencies (#20, #24) are closed. `OrderItemDto`, the order items in `CollectionStore` and `OrderItemRules.IsOpen` exist.
- The app has no page yet that creates orders (`CreateOrderPage` is a placeholder until #26), so users only see matches once orders exist through the command API or #26. This does not block the issue.
- `SeriesLanguageVolumes` is only constructed in `SeriesOverview`, `SeriesOverviewTests` and `SeriesFilterTests`, so the new required property affects nothing else.
- Docker is not available in this session; no integration test is affected. The planner ran no build and no tests; the statements come from reading the code.

### Revision

_N/A._

### Follow-up candidates

_None._
