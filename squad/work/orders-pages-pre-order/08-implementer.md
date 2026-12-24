Role: implementer
Commit: eaa4fc536cbc30f4173ad81fe5ae79b9e3c37565
Verdict: done

First repair round. Covers the findings 9 to 12 of `07-reviewer.md`; everything else in `06-implementer.md` still applies.

## #25

### Changes
| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Client.Tests/Features/Orders/OrderDetailPageTests.cs` | `ItemIsEdited` extended, `AddedShopLinkLocksCommands` added | Scope: detail |
| `src/Tsundoku.Client/Features/Orders/OrderText.cs` (new) | `FormatTotal`: total price with the mark for missing prices | Scope: list and detail |
| `src/Tsundoku.Client/Features/Orders/OrderListPage.razor(.cs)`, `OrderDetailPage.razor.cs` | Use `OrderText.FormatTotal`; no change of behavior | Scope: list and detail |
| `src/Tsundoku.Client/wwwroot/css/app.css` | No top margin for `.volume-values` as the first child of a `.card` | Scope: detail |

### Deviations from the plan
- `OrderText` is a new helper the plan does not name; it follows from finding 11.

### Tests
- Changed: `OrderDetailPageTests.ItemIsEdited`. Another user stores the item with version 9 and another price while the form is open; the command must carry version 7.
- New: `OrderDetailPageTests.AddedShopLinkLocksCommands`.
- `OrderText.FormatTotal` has no test of its own. The existing tests in `OrderListPageTests` and `OrderDetailPageTests` check its texts and pass unchanged.

### Repairs
- Finding 9: `fixed` in `ItemIsEdited`. With `UpdateItem(Item, ...)` temporarily in `OrderItemForm`, it fails (expected 7, actual 9).
- Finding 10: `fixed` with `AddedShopLinkLocksCommands`. With `Order?.Url != null` temporarily removed from `GetControls`, it fails (the button is not locked).
- Finding 11: `fixed` with `OrderText.FormatTotal`, used by both pages.
- Finding 12: `fixed` in `app.css`. The lists on the page of a volume and in the order items follow another element, so the rule does not match them.

### Follow-up candidates
_None_ besides those in `00-lead.md`.

## #27

No finding and no change in this round.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 411 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 730 passed, `Tsundoku.Server.Tests` 235 passed, none failed or skipped.
- Not run: tests with `Category=Integration`, because Docker is not available (`docker info` fails).
- Not checked: the space of finding 12 in a browser; the style was only checked by reading.

### Notes
- Both temporary changes were reverted before the checks above.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
