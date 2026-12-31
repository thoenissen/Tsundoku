Role: planner
Commit: 09e594977515aed36dd635943ed453571363e6da
Verdict: plan ready

This file holds the whole plan and replaces `01-planner.md`, `02-planner.md` and `04-planner.md`.

## Goal

Today the app can show and edit orders but not create one; `/orders/new` is a placeholder. After this change, a user enters shop, date, link and order number there, picks volumes of any series, adjusts price and expected delivery date per volume, and creates the order in one step, which sets all its volumes to `Ordered`. From the volume grid of a series, "Order selected" opens the same page with the selected volumes already in it. The order list gets a "New order" button.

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
- State: `OrderDraft`, created once and only after the store is loaded. The page reads it only through a property that returns `null` while `Store.IsLoaded` is `false` and creates the draft on the first access afterwards. This matters because `GetControls` is called after every rendering and by `IsLocked`, so also before the load; a draft created then would have the date in the time zone of the browser (`CollectionCalendar` falls back to it) and would drop every preselected volume as unknown. Before the load, `GetControls` therefore contains no items.
- Layout from top to bottom:
  1. `<form id="create-order-form" novalidate>` with `OrderFields`. The `required` inputs would otherwise make the browser stop the submission: no `submit` event is raised, and the user sees only the message of the browser, in its language, instead of the errors of the page. `required` stays for screen readers. `OrderForm` keeps its behavior and gets no `novalidate`.
  2. `OrderVolumePicker`.
  3. The note `CreateOrder.ReceivedLeftOut` if it applies, then one card per item (`OrderDraftItemEntry`). Without items, the hint `CreateOrder.NoItems`, or after an invalid submission the error `CreateOrder.VolumesMissing` in its place.
  4. Submit button with `form="create-order-form"`.
  5. `action-bar` with the problem text, outside the `fieldset`, as in `OrderDetailPage`.
- The picker and the item inputs stay outside the `<form>`, so that Enter in the search or in a price does not create the order.
- Submit, in this order:
  1. If `CanSubmit` is `false` or `IsLocked` is set, nothing happens, so a second tap does not show errors either.
  2. If the draft is invalid, `_isValidated` is set, `_problem` is reset to `None`, and nothing is sent. The errors appear at the fields, and the bar shows `CreateOrder.InputInvalid`, because the invalid field can be far above the button.
  3. Otherwise the command is passed to `CollectionPage.SubmitAsync` without changing any state of the page before. `_isValidated` stays as it is, and `ShowOutcome` resets `_problem` with the step `Started`.

  This differs from the existing forms, which set `_isValidated` first. Here `_isValidated` and `_problem` are part of `GetControls`, and `IsLocked` compares its current value with the rendered one. A change before the call would look like replaced controls: `SubmitAsync` would return without sending and without a message, and the first tap on a complete form would do nothing. Say so in a comment.
- Text of the bar: the text of `_problem` if there is one, otherwise `CreateOrder.InputInvalid` if `_isValidated` is set and the draft is invalid. In this order, a volume that becomes unavailable while an order is unanswered does not hide "Try again".
- `CreateOrder.InputInvalid` disappears with the last error. The inputs are in child components, and Blazor renders only the component whose handler ran, so `OrderFields` and `OrderItemFields` raise `OnChanged` after a changed value, and the page (through `OrderDraftItemEntry` for the items) handles it, which renders it again. `OrderForm` and `OrderItemForm` do not need the callback.
- The submit button and "Remove" are disabled by `IsLocked`, and the handler of the page that removes an item also returns if `IsLocked` is set, because a second tap can arrive before the button is rendered as disabled. Otherwise the second tap of a double tap would remove the next item, which moves up, or an item of the page that "Order selected" has just opened, without any notice. The cost: the next item can be removed only after one second.
- The tiles of the picker are not locked, because a lock after every added volume would prevent picking several in a row. They are above the items, so adding or removing one does not move them, and a second tap visibly undoes the first, as in the volume grid. Accepted: after an invalid submission without items, the second tap of a double tap could hit a tile that was pushed down; the added volume appears as an item and can be removed.
- `GetControls` contains the load state, `_problem`, `_isValidated`, and the volume IDs of the items with their availability. `_isValidated` is part of it, because the errors of the first invalid submission push the items down under the finger that tapped "Create order". The errors themselves and `CreateOrder.InputInvalid` are not part of it: correcting the last field and tapping "Create order" must send the order.
- `ShowOutcome`:
  - `Answered` without rejection (`Applied` or `Duplicate`): open `orders/{id}` with `ReplaceHistoryEntry = true`, so that "back" does not return to the filled form and invite a second order.
  - `Answered` with a rejection, or `Invalid`: `CreateOrder.NotCreated`. The input stays. The dispatcher has pulled by then, so an unavailable volume is already marked. A new attempt builds a new command.
  - `Unanswered`: open the order if `Store.FindOrder` already returns it (the pull after the lost answer delivered it; `SyncService.PullAsync` removes abandoned commands also when it fails, so this is never the projection). Otherwise show `SeriesDetail.Unconfirmed` and "Try again" (`RetryAsync`), as on the order page.

New enum `CreateOrderProblem` (`None`, `NotCreated`, `Unconfirmed`).

### `Features/Orders`: draft and command

- `OrderDraft`: `OrderInput Input`, `IReadOnlyList<OrderDraftItem> Items`; adds and removes a volume, at most one item per volume, in the order of adding.
- `OrderDraftItem`: `VolumeDto`, `EditionDto` and `SeriesDto` as they were when added, and `OrderItemInput Input`. Title, edition and cover are shown from this snapshot, status and availability from the current volume of the store. Deleting a series also deletes its editions and volumes, so with the volume alone the marked item would only be called "Volume 3", and the user could not tell which one to remove. A volume whose edition or series is not in the store counts as unknown and cannot be added.
- `OrderItemInput.FromVolume(VolumeDto volume, DateOnly today, CultureInfo culture)`: price from `ListPrice`, formatted as in `FromItem`; expected delivery date from `ReleaseDate` if it is after `today`, otherwise blank (maintainer answer 1; departs from the issue, which says "release date" without a condition). Reason: a released volume would otherwise count as an overdue delivery from the moment it is ordered. Defaults apply only when the volume is added; a later change of the volume does not overwrite the input.
- `OrderCommands.Create(OrderInput input, IReadOnlyList<OrderDraftItem> items, DateTimeOffset now)`. Item IDs are `Guid.CreateVersion7(now.AddMilliseconds(index))`: the order page sorts items by ID, and IDs created in the same millisecond are not ascending (checked with 20 IDs in a row), so items would otherwise appear in random order.
- A volume that is received or deleted while the page is open stays in the list with `CreateOrder.VolumeUnavailable` and blocks the submission until it is removed (maintainer answer 5). Reason: dropping it silently would create an order the user did not review, and the server rejects the whole order for one such volume.

### `Features/Orders`: components

- `OrderFields.razor(.cs)`: the four fields of `OrderForm` moved into a component with `Input`, `ShowErrors` and optional `Shops`, following `EditionFields`. `OrderForm` uses it without `Shops`. The element IDs `order-form-*` stay, so existing tests keep working.
  - With `Shops`, the shop input refers to a `<datalist>`. No component library is allowed, and the native element brings keyboard and screen reader support. Omit `autocomplete="off"` on the shop input in this case: some browsers may suppress the list with it (not verified for current versions), and the only cost is the browser's own history among the suggestions.
  - Suggestions: distinct shops of `Store.GetOrders()`, compared without case, most recent order first, with the spelling of the most recent order.
- `OrderItemFields.razor(.cs)`: price and expected delivery date moved out of `OrderItemForm`, with `Input`, `IdPrefix` and `ShowErrors`. `OrderItemForm` keeps its prefix `order-item-form`; an item of the draft uses `order-draft-item-{volumeId}`.
  - Accepted: an incompletely entered expected delivery date is treated as blank on `/orders/new`. The browser reports it as an empty value, so the page cannot tell it from a blank one without JavaScript. The date is optional, the created order opens at once and shows it as missing, and it can be corrected there. An incomplete order date does not get lost: it is reported as `OrderFields.OrderDateInvalid`, because this date is mandatory.
- `OrderDraftItemEntry.razor(.cs)`: cover, title, edition and current status (icon and text, so that an already ordered volume is recognizable), `OrderItemFields`, the unavailable message and "Remove", which is disabled by the parameter `IsLocked`. Raises events only.
- The title "Series – Volume 3" in `OrderItemEntry.Title` moves to `OrderText`, so both components use it. It takes the series and the volume.
- `OrderVolumePicker.razor(.cs)`: search field with `role="search"`, and below it one block per matching edition: "Series – Edition" and a `volume-grid` of `VolumeTile` with `IsSelecting`. A tap adds the volume, a second tap removes it (maintainer answer 4). Parameters: the selected volume IDs and `OnVolumeToggled`, so the follow-up "add a volume to an existing order" (#95) can reuse it.
  - The picker holds the search text and the list from `OrderableEditions.Create`. It creates the list in `OnInitialized` and again on `Store.Changed`, and unsubscribes in `Dispose`, as `SeriesListPage` does. It is rendered only after the load. A key press therefore only filters the finished list, and a change elsewhere on the page does not build it again.
  - Blank search: no results. At most 10 editions are shown (maintainer answer 5), with the hint `CreateOrder.MoreMatches` if there are more, because one letter could otherwise render the whole collection.
- `OrderableEdition` (series, edition, volumes) and `OrderableEditions.Create(CollectionStore)`: every edition with at least one volume that can be ordered; series by title, volumes by number. Reads every entity type once, as `SeriesOverview` does.

### Shared text search and rule

- `Features/Series/TitleSearch.cs`: the word matching of `SeriesFilter` (every word in any of the texts, ignoring case and accents) becomes a static method that `SeriesFilter` and the picker use. The picker passes the three titles and the edition name.
- `OrderItemRules.CanBeOrdered(VolumeStatus status)` in `Tsundoku.Shared` replaces the comparison with `Received` in `OrderCommandHandler.CheckVolume` and `CommandProjection.CanBeOrdered`, and is used by all new code. Behavior stays the same.

### From the volume grid

- `VolumeSelectionBar`: additional button "Order selected" below the status buttons, new parameters `CanOrder` and `OnOrdered`. It is disabled if no selected volume can be ordered. It needs no lock of its own: it sends no command, and the opened page starts locked.
- `SeriesDetailPage` opens `orders/new` with the IDs of all selected volumes in `NavigationOptions.HistoryEntryState`. `CreateOrderPage` reads `Navigation.HistoryEntryState`. A small static class `OrderSelection` in `Features/Orders` writes and reads the value; it ignores anything that is not an ID.
- Reasons against the alternatives: "Select all" can select 500 volumes, and a query string of 18 kB would exceed the default limit of the server for a request line on reload; a scoped service would keep a selection that has to be cleared again. bUnit supports the state (checked with 2.15.2: `HistoryEntryState` is set by the navigation and cleared by the next one).
- Prefill: volumes that can be ordered become items in grid order. Volumes that are already ordered are included, and their item shows the status. Received ones are left out, and `CreateOrder.ReceivedLeftOut` states how many (maintainer answer 2). The text is not shown if none was left out. Unknown IDs are ignored.

### Order list

`OrderListPage.razor`: button "New order" linking to `orders/new`, placed like "Add series" in `SeriesListPage`, so also while the list is empty or loading (maintainer answer 3).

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
  - `/orders/new`: fields with their defaults, suggestions from previous shops, picker across all series without received volumes (one block per edition, at most 10 editions per search), item defaults (price from the list price; expected delivery date from the release date only if it is after today), one item per volume, prefill from the volume grid, a volume received or deleted in the meantime stays marked and blocks the order until it is removed, opening the created order, "Create order" and "Remove" locked for a moment as on the page of a series.
  - `/orders`: button that creates an order.
  - `/series/{id}`: ordering the selection opens `/orders/new`; received volumes are left out, and the form says how many.
- `docs/architecture.md`, "Client data layer": add `CreateOrderPage` to the pages derived from `CollectionPage`; one sentence on passing the selection through the state of the history entry and why.
- Section 7.1 stays as it is.

## Tests

All in `tests/Tsundoku.Client.Tests`; no new integration tests, because the server behavior does not change and is covered.

`Features/Orders/CreateOrderPageTests` (new; `CollectionServerStub`, `FakeTimeProvider`):

- `OrderWithVolumesOfThreeSeriesIsCreated`: search and tap one volume in each of three series, fill in the shop, wait for the end of the lock, and tap "Create order" exactly once on the form that was never submitted before. Exactly one `CreateOrderCommand` with three items in the order of adding and ascending IDs; all three volumes are `Ordered` in the store; `orders/{id}` is opened and replaces the history entry.
- `SelectionOfVolumeGridIsPrefilled`: navigate with an `OrderSelection` state. Items in the given order with their defaults; an already ordered volume is included and shows its status; a received volume is left out and counted; an unknown ID is ignored.
- `OpenedWithoutSelectionIsEmpty`: no items, the hint `CreateOrder.NoItems` is shown, the order date is today in the configured time zone (time chosen so that UTC has another date).
- `PreviousShopsAreSuggested`: distinct, most recent first.
- `PickerOffersOnlyVolumesNotReceived`: received volumes and editions with nothing else are missing; an already ordered volume is offered with its status.
- `SearchMatchesTitlesAndEdition` (theory), `BlankSearchShowsNothing`, `NumberOfResultsIsLimited`.
- `TapOnSelectedVolumeRemovesItem` and `ItemCanBeRemoved`.
- `ChangedItemValuesAreSent`: changed price and date, and blank values as `null`.
- `InvalidInputIsNotSent` (theory, one tap each: shop missing, date missing, address invalid, price invalid, no volume): error text at the field, text in the bar, no command.
- `BrowserDoesNotValidateForm`: the form has the attribute `novalidate`. The test is needed because bUnit raises `submit` either way.
- `CorrectedInputHidesMessage`: after an invalid submission, correcting the last invalid value (once a field of the order, once a price) removes the text from the bar without another submission.
- `CorrectedOrderIsSentWithOneTap`: after an invalid submission, a correction and the end of the lock, one tap sends exactly one command.
- `VolumeReceivedInMeantimeBlocksOrder`: item marked, nothing sent; the order can be created after the removal.
- `SeriesDeletedInMeantimeBlocksOrder`: the same after the whole series was deleted, with items of two series; the marked item still shows the title of its series and the edition.
- `RejectedOrderIsReported`: input and items stay, and after the end of the lock one tap sends a new command.
- `UnansweredOrderIsRepeated`: same command instance, order opened after the answer. A volume that becomes unavailable before the repetition does not hide "Try again".
- `UnansweredOrderThatWasStoredIsOpened`.
- `DoubleTapOnRemoveRemovesOneItem`: with three items, the second tap on the button that moved up leaves two items and sends nothing; after the lock, the next one can be removed.
- `DoubleTapThatOpensPageChangesNothing`: right after opening with a selection, neither "Remove" nor "Create order" has an effect; no error is shown either.
- `InvalidSubmissionLocksRemoval`: right after the first invalid submission, "Remove" has no effect.
- `PageWaitsForCollection`: the page is rendered before the first pull, with a selection and with a configured time zone in which the date differs from the local one of the `FakeTimeProvider`. Only heading and loading indicator are shown; after the pull, the selected volumes are items and the order date is today in the configured time zone.
- `LoadFailureOffersReload`.
- `PickerShowsVolumeAddedInMeantime`: with an open search, a volume that arrives with a pull appears.

Other classes:

- `Features/Orders/OrderItemInputTests`: `FromVolume` with price in German and invariant culture; missing price; release date yesterday, today, tomorrow and missing.
- `Features/Orders/OrderSelectionTests` (new): round trip; blank and malformed states give no IDs.
- `Features/Orders/OrderItemRulesTests`: `CanBeOrdered` for every status.
- `Features/Orders/OrderListPageTests`: the link to `orders/new` is shown, also with an empty list.
- `Features/Series/SeriesDetailPageTests`:
  - `SelectedVolumesAreOrdered`: selection across two editions opens `orders/new` with these IDs and sends no command.
  - `OnlyReceivedVolumesCannotBeOrdered`: button disabled for an empty selection and for received volumes only.
- `Features/Series/SeriesFilterTests`, `OrderDetailPageTests`, `OrderProjectionTests` and the integration tests in `OrderCommandApiTests` stay unchanged and guard the refactorings.

Layout check in Chromium (maintainer instruction in `00-lead.md`), phone and desktop width, `en` and `de`: `/orders/new` empty, with search results, with several items, with all validation errors, with the left-out note, with an unavailable volume and with the unconfirmed bar; `/series/{id}` with the selection bar; `/orders`; `/orders/{id}` with both edit forms open in turn, because their fields move into components.

Behavior to check in the same run, because bUnit cannot show it, or not completely:

- Tapping "Create order" on the untouched form shows the errors at the shop and the volumes and the text in the bar, and no message of the browser.
- One tap on "Create order" on a complete form that was never submitted creates the order.
- An order date with a deleted day is reported at the field.
- The shop suggestions appear.
- An expected delivery date with a deleted day: the order is created without a date, and `/orders/{id}` shows it as missing. This is the accepted behavior; report it if it differs.

## Out of scope

- Adding a volume to an existing order (#95) and deleting an order (#91).
- The first tap on "Save" that gets lost when an error text disappears (#96). The new page behaves like the existing forms.
- Shop suggestions when editing an existing order: the issue names only `/orders/new`.
- Creating a volume from the picker, and searching by ISBN or volume number.
- `novalidate` for the existing forms, and an error for an incomplete expected delivery date.
- Keeping an unfinished order when the user leaves the page.

## Open questions

_None._

## Notes

- The default of the expected delivery date departs from the text of the issue by decision of the maintainer. The pull request should mention it.
- Dependencies #21 and #25 are closed. The issue has no comments.
- The first criterion already holds on the server and in the projection; what is missing is the page that sends the command.
- Visible details decided without a question, because an existing page sets the pattern: after the creation, the new order opens (as `/series/new` opens the series), and problems and "Try again" appear in the sticky bar (as on `/orders/{id}`).
- After a reload of `/orders/new`, the form is expected to start empty, because Blazor does not restore the history state on startup. This was not checked in a browser; the behavior is acceptable either way.
- `SeriesDetailPageTests.WaitForUnlockAsync` asserts that no button is disabled. A test that selects only received volumes then needs another way to wait, because "Order selected" stays disabled.
- The issue asks for no limit on the number of items, and `SyncCommandValidator` has none. A selection of several hundred volumes renders two inputs each; the plan adds no limit.
- Checked in headless Chromium with a static page: a button with `form="..."` raises no `submit` event while a `required` input is blank, and raises it if the form has `novalidate`. A date input with a deleted day raises `change` with an empty value; one that was blank and is entered partly raises no `change`. In both cases only `validity.badInput` tells it from a blank input.
- Playwright is installed globally for Node (`$(npm root -g)/playwright`) and starts the installed Chromium without further settings.

## Revision

### Second revision

Finding of `05-plan-reviewer.md`, checked against `CollectionPage`; it holds: `IsLocked` calls `GetControls` at the time of the check, and `SubmitAsync` returns if the value differs from the rendered one.

| # | Addressed by |
|---|---|
| 7 (blocking) | "Submit": `_isValidated` is set only for an invalid draft, and nothing in `GetControls` changes before `SubmitAsync` is called. `OrderWithVolumesOfThreeSeriesIsCreated` taps exactly once on a form that was never submitted; the Chromium run repeats it. |

Consequences checked in the rest of the plan:

- `_problem` is part of `GetControls` too, so resetting it before a valid submission would have the same effect after a rejected order. It is left to `ShowOutcome`; `RejectedOrderIsReported` covers it with one tap.
- After an invalid submission, `_isValidated` stays set, so it does not change again before the valid one: `CorrectedOrderIsSentWithOneTap`.
- An order rejected on the first tap leaves `_isValidated` unset. Nothing is missing then: the bar shows `CreateOrder.NotCreated`, and an unavailable volume is marked regardless of `_isValidated`.
- The handler checks the lock before it validates. Otherwise the second tap that hits the page just opened could still show errors.
- "Remove" and the tiles change the items without `SubmitAsync`, and "Try again" uses `RetryAsync`, which does not regard the lock. They are not affected.

### First revision

Findings of `03-plan-reviewer.md`. All six were checked against the code, 1 and 6 also in Chromium, and all hold.

| # | Addressed by |
|---|---|
| 1 (blocking) | `novalidate` on `create-order-form`; `OrderForm` unchanged. Test `BrowserDoesNotValidateForm`, and the untouched form in the Chromium check. |
| 2 | `IsLocked` for `OrderDraftItemEntry` and in the handler of the page. Tests `DoubleTapOnRemoveRemovesOneItem` and `DoubleTapThatOpensPageChangesNothing` replace the two former double tap tests. |
| 3 | The draft is `null` until the store is loaded, also for `GetControls`. `PageWaitsForCollection` renders first and pulls afterwards, with a selection and another time zone. |
| 4 | `OrderDraftItem` keeps edition and series too. Test `SeriesDeletedInMeantimeBlocksOrder`. |
| 5 | `OrderVolumePicker` keeps the list and rebuilds it on `Store.Changed`. Test `PickerShowsVolumeAddedInMeantime`. |
| 6 | Accepted with reasons under `OrderItemFields`; checked in the Chromium run. |

Found during the first revision, not part of the review:

- The text in the bar would have stayed after the correction, because a change in a child component does not render the page: callback `OnChanged`, test `CorrectedInputHidesMessage`. Derived from how Blazor handles events, not run.
- The errors of the first invalid submission can move "Remove" under the finger: `_isValidated` is part of `GetControls`, test `InvalidSubmissionLocksRemoval`.
- The order of the texts in the bar was open: `_problem` comes first, so "Try again" cannot be hidden.

The maintainer's answers in `00-lead.md` stay addressed as before:

| Answer | Addressed in |
|---|---|
| 1. Expected delivery date only from a release date after today | `OrderItemInput.FromVolume`; `OrderItemInputTests` |
| 2. Received volumes are left out and counted, ordered ones are taken over with their status | "From the volume grid"; `SelectionOfVolumeGridIsPrefilled` |
| 3. "New order" button on `/orders` | "Order list"; `OrderListPageTests` |
| 4. Picker with one block per edition and volume tiles | `OrderVolumePicker`; `TapOnSelectedVolumeRemovesItem`, `PickerOffersOnlyVolumesNotReceived` |
| 5. An unavailable volume stays marked and blocks the order; at most 10 editions per search | "draft and command", `OrderVolumePicker`; `VolumeReceivedInMeantimeBlocksOrder`, `NumberOfResultsIsLimited` |

## Follow-up candidates

_None._
