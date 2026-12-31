Role: planner
Commit: a8cf50a
Verdict: open questions

The plan is complete and written on the recommended answer to each open question. Where another answer changes it, the question says what changes.

## Goal

Today the app can show and edit orders but not create one; `/orders/new` is a placeholder. After this change, a user enters shop, date, link and order number there, picks volumes of any series, adjusts price and expected delivery date per volume, and creates the order in one step, which sets all its volumes to `Ordered`. From the volume grid of a series, "Order selected" opens the same page with the selected volumes already in it.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| An order with volumes from three series sets all of them to `Ordered` | `CreateOrderPage` sends one `CreateOrderCommand` with all items. The server handler and the client projection already set the status. | `CreateOrderPageTests.OrderWithVolumesOfThreeSeriesIsCreated` (new). The rule itself is already covered by `OrderCommandApiTests.OrderingSetsVolumesToOrdered` (integration, one series per volume) and `OrderProjectionTests.OrderingSetsVolumesToOrdered`. |
| Ordering from the volume grid prefills the selected volumes | "Order selected" in `VolumeSelectionBar`; `SeriesDetailPage` passes the IDs to `/orders/new` | `SeriesDetailPageTests.SelectedVolumesAreOrdered` and `CreateOrderPageTests.SelectionOfVolumeGridIsPrefilled` (both new) |
| Code, comments and documentation are in English | All new files | Review |
| Formatter applied, no warnings, tests added and passing | Implementer | Build, tests, `reihitsu-format --check` |
| All new UI texts exist in `en` and `de` | Keys below | Existing `SharedResourcesTests` |

Scope items without a criterion of their own (shop suggestions, date default, search, item defaults) are mapped under `Tests`.

## Approach

No server API, command or schema change is needed: `CreateOrderCommand`, its validation, handler and projection exist.

### `Features/Orders`: page

`CreateOrderPage.razor` + new `CreateOrderPage.razor.cs`, deriving from `CollectionPage`, replaces the placeholder.

- Reason for `CollectionPage`: it already provides the check with `SyncCommandValidator`, the single running request, the retry with the same command instances (so an unanswered order is never created twice) and the double-tap lock. `StartVisit` is not needed, because the page has no ID. Extend the summary of `CollectionPage`, which only speaks of a page that shows an entity.
- Loading, load failure and the `fieldset` disabled by `CanSubmit` as in `OrderDetailPage`. The `h1` `Pages.CreateOrder` is always shown, also while loading (`PageTests` expects it).
- State: `OrderDraft`, created once and only after the store is loaded, for example by a lazily evaluated property that is read only in the loaded branch. Before the load, `CollectionCalendar.Today` would use the time zone of the browser.
- Layout from top to bottom:
  1. `<form id="create-order-form">` with `OrderFields`.
  2. `OrderVolumePicker`.
  3. One card per item (`OrderDraftItemEntry`), or a hint that no volume is selected.
  4. Submit button with `form="create-order-form"`.
  5. `action-bar` with the problem text, outside the `fieldset`, as in `OrderDetailPage`.
- The picker and the item inputs stay outside the `<form>`, so that Enter in the search or in a price does not create the order.
- Submit: sets `_isValidated`. If the draft is invalid, nothing is sent, the errors appear at the fields, and the bar shows `CreateOrder.InputInvalid`, because the invalid field can be far above the button. That text is derived from `_isValidated` and the validity of the draft, so it disappears with the last error.
- The submit button is disabled by `IsLocked`. `GetControls` contains the load state, the problem and the volume IDs of the items with their availability: removing an item moves the submit button up under the finger.
- `ShowOutcome`:
  - `Answered` without rejection (`Applied` or `Duplicate`): open `orders/{id}` with `ReplaceHistoryEntry = true`, so that "back" does not return to the filled form and invite a second order.
  - `Answered` with a rejection, or `Invalid`: `CreateOrder.NotCreated`. The input stays. The dispatcher has pulled by then, so an unavailable volume is already marked. A new attempt builds a new command.
  - `Unanswered`: open the order if `Store.FindOrder` already returns it (the pull after the lost answer delivered it; `SyncService.PullAsync` removes abandoned commands also when it fails, so this is never the projection). Otherwise show `SeriesDetail.Unconfirmed` and "Try again" (`RetryAsync`), as on the order page.

New enum `CreateOrderProblem` (`None`, `NotCreated`, `Unconfirmed`).

### `Features/Orders`: draft and command

- `OrderDraft`: `OrderInput Input`, `IReadOnlyList<OrderDraftItem> Items`; adds and removes a volume, at most one item per volume, in the order of adding.
- `OrderDraftItem`: `VolumeDto Volume` as it was when added, and `OrderItemInput Input`. The snapshot keeps an item displayable after its volume was deleted.
- `OrderItemInput.FromVolume(VolumeDto volume, DateOnly today, CultureInfo culture)`: price from `ListPrice`, formatted as in `FromItem`; expected delivery date from `ReleaseDate` if it is after `today`, otherwise blank (question 1). Defaults apply only when the volume is added; a later change of the volume does not overwrite the input.
- `OrderCommands.Create(OrderInput input, IReadOnlyList<OrderDraftItem> items, DateTimeOffset now)`. Item IDs are `Guid.CreateVersion7(now.AddMilliseconds(index))`: the order page sorts items by ID, and IDs created in the same millisecond are not ascending (checked with 20 IDs in a row), so items would otherwise appear in random order.
- A volume that is received or deleted while the page is open stays in the list with `CreateOrder.VolumeUnavailable` and blocks the submission until it is removed. Reason: dropping it silently would create an order the user did not review, and the server rejects the whole order for one such volume.

### `Features/Orders`: components

- `OrderFields.razor(.cs)`: the four fields of `OrderForm` moved into a component with `Input`, `ShowErrors` and optional `Shops`, following `EditionFields`. `OrderForm` uses it without `Shops`. The element IDs `order-form-*` stay, so existing tests keep working.
  - With `Shops`, the shop input refers to a `<datalist>`. No component library is allowed, and the native element brings keyboard and screen reader support. Omit `autocomplete="off"` on the shop input in this case: some browsers may suppress the list with it (not verified for current versions), and the only cost is the browser's own history among the suggestions.
  - Suggestions: distinct shops of `Store.GetOrders()`, compared without case, most recent order first, with the spelling of the most recent order.
- `OrderItemFields.razor(.cs)`: price and expected delivery date moved out of `OrderItemForm`, with `Input`, `IdPrefix` and `ShowErrors`. `OrderItemForm` keeps its prefix `order-item-form`; an item of the draft uses `order-draft-item-{volumeId}`.
- `OrderDraftItemEntry.razor(.cs)`: cover, title, edition and current status (icon and text, so that an already ordered volume is recognizable), `OrderItemFields`, the unavailable message and "Remove". Raises an event only.
- The title "Series – Volume 3" in `OrderItemEntry.Title` moves to `OrderText`, so both components use it.
- `OrderVolumePicker.razor(.cs)`: search field with `role="search"`, and below it one block per matching edition: "Series – Edition" and a `volume-grid` of `VolumeTile` with `IsSelecting`. A tap adds the volume, a second tap removes it (question 4). Parameters: the selected volume IDs and `OnVolumeToggled`, so the follow-up "add a volume to an existing order" (#95) can reuse it.
  - Blank search: no results. At most 10 editions are shown, with the hint `CreateOrder.MoreMatches` if there are more, because one letter could otherwise render the whole collection.
- `OrderableEdition` (series, edition, volumes) and `OrderableEditions.Create(CollectionStore)`: every edition with at least one volume that can be ordered; series by title, volumes by number. Reads every entity type once, as `SeriesOverview` does.

### Shared text search and rule

- `Features/Series/TitleSearch.cs`: the word matching of `SeriesFilter` (every word in any of the texts, ignoring case and accents) becomes a static method that `SeriesFilter` and the picker use. The picker passes the three titles and the edition name.
- `OrderItemRules.CanBeOrdered(VolumeStatus status)` in `Tsundoku.Shared` replaces the comparison with `Received` in `OrderCommandHandler.CheckVolume` and `CommandProjection.CanBeOrdered`, and is used by all new code. Behavior stays the same.

### From the volume grid

- `VolumeSelectionBar`: additional button "Order selected" below the status buttons, new parameters `CanOrder` and `OnOrdered`. It is disabled if no selected volume can be ordered. It needs no lock of its own: it sends no command, and the opened page starts locked.
- `SeriesDetailPage` opens `orders/new` with the IDs of all selected volumes in `NavigationOptions.HistoryEntryState`. `CreateOrderPage` reads `Navigation.HistoryEntryState`. A small static class `OrderSelection` in `Features/Orders` writes and reads the value; it ignores anything that is not an ID.
- Reasons against the alternatives: "Select all" can select 500 volumes, and a query string of 18 kB would exceed the default limit of the server for a request line on reload; a scoped service would keep a selection that has to be cleared again. bUnit supports the state (checked with 2.15.2: `HistoryEntryState` is set by the navigation and cleared by the next one).
- Prefill: volumes that can be ordered become items in grid order. Received ones are left out, and `CreateOrder.ReceivedLeftOut` states how many (question 2). Unknown IDs are ignored.

### Order list

`OrderListPage.razor`: button "New order" linking to `orders/new`, placed like "Add series" in `SeriesListPage` (question 3).

### CSS

`wwwroot/css/app.css`: item fields below each other on phones and side by side from 48rem; spacing of picker blocks and item cards. Everything else reuses existing classes. `.form__row` is not suitable: it has two columns on phones too, and "Voraussichtliche Lieferung" would wrap next to a one-line label.

## Data and migrations

_None._

## Localization and configuration

No settings. New keys in `SharedResources.resx` and `SharedResources.de.resx`:

| Key | en | de |
|---|---|---|
| `SeriesDetail.OrderSelected` | Order selected | Auswahl bestellen |
| `CreateOrder.Create` | Create order | Bestellung anlegen |
| `CreateOrder.Volumes` | Volumes | Bände |
| `CreateOrder.Search` | Search series | Serien durchsuchen |
| `CreateOrder.NoMatches` | No volume that can be ordered matches the search. | Kein bestellbarer Band entspricht der Suche. |
| `CreateOrder.MoreMatches` | There are more matches. Refine the search to see them. | Es gibt weitere Treffer. Verfeinere die Suche, um sie zu sehen. |
| `CreateOrder.NoItems` | No volumes selected yet. | Noch keine Bände ausgewählt. |
| `CreateOrder.VolumesMissing` | Select at least one volume. | Wähle mindestens einen Band aus. |
| `CreateOrder.RemoveItem` | Remove | Entfernen |
| `CreateOrder.VolumeUnavailable` | This volume was received or deleted in the meantime. Remove it to create the order. | Dieser Band wurde inzwischen erhalten oder gelöscht. Entferne ihn, um die Bestellung anzulegen. |
| `CreateOrder.ReceivedLeftOut` | Already received and therefore left out: {0} | Bereits erhalten und daher ausgelassen: {0} |
| `CreateOrder.InputInvalid` | Check the marked entries. | Prüfe die markierten Eingaben. |
| `CreateOrder.NotCreated` | The order could not be created. Check the volumes and try again. | Die Bestellung konnte nicht angelegt werden. Prüfe die Bände und versuche es erneut. |

"Remove" needs the title of the item as accessible name (`aria-label` or visually hidden text), because the button repeats per item.

Reused: `Pages.CreateOrder`, `OrderFields.*`, `OrderItemFields.*`, `VolumeFields.ListPriceInvalid`, `VolumeStatus.*`, `SeriesDetail.Unconfirmed`, `Common.TryAgain`, `Collection.LoadFailed`.

## Concept and documentation

- `docs/concept.md`, section 10:
  - `/orders/new`: fields with their defaults, suggestions from previous shops, picker across all series without received volumes, item defaults, one item per volume, prefill from the volume grid, handling of a volume that becomes unavailable, opening the created order, button lock.
  - `/orders`: button that creates an order.
  - `/series/{id}`: ordering the selection opens `/orders/new`; received volumes are left out.
- `docs/architecture.md`, "Client data layer": add `CreateOrderPage` to the pages derived from `CollectionPage`; one sentence on passing the selection through the state of the history entry and why.
- Section 7.1 stays as it is.

## Tests

All in `tests/Tsundoku.Client.Tests`; no new integration tests, because the server behavior does not change and is covered.

`Features/Orders/CreateOrderPageTests` (new; `CollectionServerStub`, `FakeTimeProvider`):

- `OrderWithVolumesOfThreeSeriesIsCreated`: search and tap one volume in each of three series, fill in the shop, submit. Exactly one `CreateOrderCommand` with three items in the order of adding and ascending IDs; all three volumes are `Ordered` in the store; `orders/{id}` is opened and replaces the history entry.
- `SelectionOfVolumeGridIsPrefilled`: navigate with an `OrderSelection` state. Items in the given order with their defaults; a received volume is left out and counted; an unknown ID is ignored.
- `OpenedWithoutSelectionIsEmpty`: no items, the order date is today in the configured time zone (time chosen so that UTC has another date).
- `PreviousShopsAreSuggested`: distinct, most recent first.
- `PickerOffersOnlyVolumesNotReceived`: received volumes and editions with nothing else are missing; an already ordered volume is offered with its status.
- `SearchMatchesTitlesAndEdition` (theory), `BlankSearchShowsNothing`, `NumberOfResultsIsLimited`.
- `TapOnSelectedVolumeRemovesItem` and `ItemCanBeRemoved`.
- `ChangedItemValuesAreSent`: changed price and date, and blank values as `null`.
- `InvalidInputIsNotSent` (theory: shop missing, date missing, address invalid, price invalid, no volume): error text at the field, text in the bar, no command.
- `VolumeReceivedInMeantimeBlocksOrder` and the same for a deleted volume: item marked, nothing sent; the order can be created after the removal.
- `RejectedOrderIsReported`: input and items stay, a new attempt sends a new command.
- `UnansweredOrderIsRepeated`: same command instance, order opened after the answer.
- `UnansweredOrderThatWasStoredIsOpened`.
- `DoubleTapOnRemoveDoesNotCreateOrder` and `DoubleTapThatOpensPageDoesNotCreateOrder`.
- `PageWaitsForCollection`, `LoadFailureOffersReload`.

Other classes:

- `Features/Orders/OrderItemInputTests`: `FromVolume` with price in German and invariant culture; missing price; release date yesterday, today, tomorrow and missing.
- `Features/Orders/OrderSelectionTests` (new): round trip; blank and malformed states give no IDs.
- `Features/Orders/OrderItemRulesTests`: `CanBeOrdered` for every status.
- `Features/Orders/OrderListPageTests`: the link to `orders/new` is shown, also with an empty list.
- `Features/Series/SeriesDetailPageTests`:
  - `SelectedVolumesAreOrdered`: selection across two editions opens `orders/new` with these IDs and sends no command.
  - `OnlyReceivedVolumesCannotBeOrdered`: button disabled for an empty selection and for received volumes only.
- `Features/Series/SeriesFilterTests`, `OrderDetailPageTests`, `OrderProjectionTests` and the integration tests in `OrderCommandApiTests` stay unchanged and guard the refactorings.

Layout check in Chromium (maintainer instruction in `00-lead.md`), phone and desktop width, `en` and `de`: `/orders/new` empty, with search results, with several items, with all validation errors, with the left-out note and with the unconfirmed bar; `/series/{id}` with the selection bar; `/orders`; `/orders/{id}` with both edit forms open in turn, because their fields move into components.

## Out of scope

- Adding a volume to an existing order (#95) and deleting an order (#91).
- The first tap on "Save" that gets lost when an error text disappears (#96). The new page behaves like the existing forms.
- Shop suggestions when editing an existing order: the issue names only `/orders/new`.
- Creating a volume from the picker, and searching by ISBN or volume number.
- Keeping an unfinished order when the user leaves the page.

## Open questions

1. **Which expected delivery date does a volume get that has already been released?** The issue says "default: release date". For a released volume that date is in the past, so every such item would count as an overdue delivery on the planned dashboard (#28) from the moment it is ordered.
   - A: The release date only if it is after today, otherwise blank. Released volumes start without a date and never become overdue unless the user enters one.
   - B: Always the release date, as written. The user has to correct or clear the date of every released volume.
   - Recommendation: A. With B, only `OrderItemInput.FromVolume` and its tests change.
2. **What happens to received volumes in the selection when "Order selected" is used?** Section 7.1 forbids ordering them, and "Select all" on a partly owned edition always includes them.
   - A: They are left out, and the form says how many. "Select all" followed by "Order selected" orders everything that is not received.
   - B: "Order selected" is disabled as soon as one received volume is selected. Nothing is left out, but the user has to deselect the received volumes one by one.
   - Recommendation: A. In both cases, volumes that are already ordered are taken over, because the concept allows several open orders per volume; their status is shown in the form.
3. **Should `/orders` get a "New order" button?** Neither the issue nor the concept names one, and no page links to `/orders/new`.
   - A: Yes, at the top, like "Add series" in the collection.
   - B: No. An order can then only be started from the volume grid of a series or by typing the address.
   - Recommendation: A.
4. **How does the volume picker show its results?**
   - A: One block per matching edition with the volume tiles known from the series page. A tap adds a volume, a second tap removes it. Several volumes of a series take one tap each on a small area; tiles show number and status, but no cover.
   - B: A list with one row per volume (cover, series, volume number, edition), searchable by title and number. One volume is easier to recognize, but several volumes of a series need long scrolling on a phone.
   - Recommendation: A. With B, `OrderVolumePicker`, its search and its tests change.

## Notes

- Dependencies #21 and #25 are closed. The issue has no comments.
- The first criterion already holds on the server and in the projection; what is missing is the page that sends the command.
- Visible details decided without a question, because an existing page sets the pattern: after the creation, the new order opens (as `/series/new` opens the series), and problems and "Try again" appear in the sticky bar (as on `/orders/{id}`).
- Visible details with no direct pattern, for the lead to confirm: a volume that becomes unavailable stays marked and blocks the order; at most 10 editions are shown per search.
- After a reload of `/orders/new`, the form is expected to start empty, because Blazor does not restore the history state on startup. This was not checked in a browser; the behavior is acceptable either way.
- `SeriesDetailPageTests.WaitForUnlockAsync` may assert that no button is disabled. A test that selects only received volumes then needs another way to wait, because "Order selected" stays disabled.
- The issue asks for no limit on the number of items, and `SyncCommandValidator` has none. A selection of several hundred volumes renders two inputs each; the plan adds no limit.

## Revision

_N/A._

## Follow-up candidates

_None._
