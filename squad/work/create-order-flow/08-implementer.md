Role: implementer
Commit: 9cd99c225cf8e7cccb533b6cbb6203bb4b25be8c
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Orders/CreateOrderPage.razor(.cs)`, `CreateOrderProblem.cs` | The page that replaces the placeholder: input, submission, outcome, lock | Volumes from three series |
| `Features/Orders/OrderDraft.cs`, `OrderDraftItem.cs`, `OrderDraftItemEntry.razor(.cs)` | Entered order and its items with the snapshot of series, edition and volume | Volumes from three series |
| `Features/Orders/OrderVolumePicker.razor(.cs)`, `OrderableEdition.cs`, `OrderableEditions.cs` | Search with a volume grid per edition, at most 10 | Volumes from three series |
| `Features/Orders/OrderSelection.cs`, `Features/Volumes/VolumeSelectionBar.razor(.cs)`, `Features/Series/SeriesDetailPage.razor(.cs)` | "Order selected" and passing the IDs in the state of the history entry | Prefill from the volume grid |
| `Features/Orders/OrderFields.razor(.cs)`, `OrderItemFields.razor(.cs)`, `OrderForm.razor`, `OrderItemForm.razor` | Fields moved into shared components | Volumes from three series |
| `Features/Orders/OrderCommands.cs`, `OrderItemInput.cs`, `OrderText.cs`, `OrderItemEntry.razor.cs` | `Create`, `FromVolume`, shared item title | Both |
| `Features/Orders/OrderListPage.razor` | "New order" button | Maintainer answer 3 |
| `Features/Series/TitleSearch.cs`, `SeriesFilter.cs` | Word matching shared with the picker | Picker |
| `src/Tsundoku.Shared/Features/Orders/OrderItemRules.cs`, `CommandProjection.cs`, `src/Tsundoku.Server/Features/Orders/OrderCommandHandler.cs` | `CanBeOrdered`, same behavior | Picker, prefill |
| `Features/Sync/CollectionPage.cs` | Summary only | - |
| `SharedResources.resx`, `SharedResources.de.resx` | The 13 keys of the plan | Texts in `en` and `de` |
| `wwwroot/css/app.css` | Picker, item cards, item fields, button row | Layout |
| `docs/concept.md`, `docs/architecture.md` | As planned | Documentation |

## Deviations from the plan
- `InvalidInputIsNotSent` covers shop, date, address and price; the case without volumes is a test of its own, `OrderWithoutVolumesIsNotSent`.
- `ToggleVolume` and `RemoveItem` also return while a request runs or is unanswered, because a tap can arrive before the controls are rendered as disabled.
- The number of left-out volumes is counted in `OrderDraft` (`ReceivedCount`).

## Tests
- New: `CreateOrderPageTests` (all tests named in the plan), `OrderSelectionTests`.
- Extended: `OrderItemInputTests`, `OrderItemRulesTests` (`OnlyReceivedVolumesCannotBeOrdered`), `OrderListPageTests` (`OrderCanBeCreated`), `SeriesDetailPageTests` (`SelectedVolumesAreOrdered`, `OnlyReceivedVolumesCannotBeOrdered`).
- The tests were written together with the code, not run before it. Two temporary mutations of `CreateOrderPage.razor.cs`, since reverted, confirmed that they detect the errors the plan reviews were about:
  - `_isValidated` set before `SubmitAsync`: 4 tests fail, among them `OrderWithVolumesOfThreeSeriesIsCreated`.
  - `RemoveItem` without the lock: 3 tests fail (`DoubleTapOnRemoveRemovesOneItem`, `DoubleTapThatOpensPageChangesNothing`, `InvalidSubmissionLocksRemoval`).

## Checks run
- `dotnet tool run reihitsu-format --force -- <changed .cs files>`, then `--check`: 0 of 425 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 235 passed, client 785 passed, none failed.
- Not run: the integration tests, because Docker is not available. `OrderCommandHandler` changed (refactoring only) and is covered by them in CI.

### Layout check in Chromium
Everything is in `/tmp/claude-0/s/038318435345/scratchpad/implementer/`, outside the repository.

1. `dotnet publish src/Tsundoku.Client -c Release -o /tmp/claude-0/s/038318435345/scratchpad/implementer/pub` (repeat after a code change; `app.css` is served from the working tree)
2. `node /tmp/claude-0/s/038318435345/scratchpad/implementer/stub.js` serves the client and the stubbed API on `http://localhost:5599`; `POST /__stub` resets the data, changes a volume, or lets commands fail or be rejected.
3. `node /tmp/claude-0/s/038318435345/scratchpad/implementer/check.js` runs all steps and writes `shots/<width>-<language>-<state>.png`.

Run in 360 x 740 (touch) and 1280 x 800, each in `en` and `de`, light theme. Last run: 0 failures, no error in the console. The script checks every state for content beyond the right edge and for cut-off button texts. I looked at a selection of the screenshots, which covers every page and state in at least one width and language, not at every combination.

| Page | States |
|---|---|
| `/orders/new` | empty; untouched form submitted; results, no match, more than 10 matches; four items with all errors; prefilled with left-out note; rejected with an unavailable volume; unconfirmed |
| `/series/{id}` | selection bar without and with a selection |
| `/orders` | list with the button |
| `/orders/{id}` | created order, open order form, open item form |

Found and fixed: the error `CreateOrder.VolumesMissing` stuck to the button below it; `.create-order-actions` now has a margin on both sides. The final run includes this.

Behavior, the same in all four combinations:
- Untouched form: errors at the shop and the volumes and the text in the bar; nothing sent.
- One tap on a complete form that was never submitted sends one command and opens the order.
- An order date with a deleted day is reported at the field.
- The shop input is linked to a list with both earlier shops, the latest first. The popup of the browser is not part of a screenshot, so it was not seen.
- An expected delivery date with a deleted day: the order is created without a date, and the order page shows it as missing, as the plan accepts. The whole field already turns blank when it is left, because Blazor writes the empty value back, so the user can see it.
- Unanswered order: "Try again" opens the order, and going back leads to the series, not to the form.
- A double click on "Remove" removes one item.
- After a reload the form is empty, as the plan expected.

Known from the existing pages: the sticky bar can cover the button or the volumes until the user scrolls.

Not checked: the dark theme and other browsers.

## Repairs
_N/A._

## Follow-up candidates
_None._
