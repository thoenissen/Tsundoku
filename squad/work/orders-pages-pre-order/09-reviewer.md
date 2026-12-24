Role: reviewer
Commit: 025617227efd0b29514459f44d9b86eebfcdb694
Verdict: #25: pass; #27: pass

## #25

### Scope
Repair delta `d196ba4..0256172`, base `origin/main` (`8c7f1e3`). The checkout is the named head, and the delta is what `08-implementer.md` describes. The repair stayed within findings 9 to 12, so its scope did not grow. Besides the delta, the pages, forms and rules of the orders and the parts of the volume page it reaches were read; the unchanged rest was not reviewed again in full.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings
- #9: `closed`. `OrderDetailPageTests.ItemIsEdited` stores version 9 while the form is open and expects version 7. With `UpdateItem(Item, ...)` in `OrderItemForm` it fails (expected 7, actual 9). Its earlier assertions are all still there.
- #10: `closed`. With `Order?.Url != null` removed from `GetControls`, `AddedShopLinkLocksCommands` fails, and it is the only test that does.
- #11: `closed`. Both pages use `OrderText.FormatTotal`, and the former copies are gone. With the mark for missing prices removed from it, `OrderListPageTests.MissingPricesAndCancelledItemsAreShown` and `OrderDetailPageTests.MissingValuesAreMarked` fail, so it needs no test of its own.
- #12: `closed`. Measured in Chromium at 375 and 1200 px: the space above the values of an order is 17 px instead of 33 px, the same as below.

### Checks run
- Deviation: the new helper `OrderText` is listed by the implementer and follows from finding 11.
- Mutations: the three named above, each run against all client tests in a scratch clone.
- Style: measured on a static page with the `app.css` of the head and the markup structure of the three places that use `.volume-values`, not in the running application. The lists on the page of a volume and in the order items are unchanged by the new rule.
- Stability: `OrderDetailPageTests` passed in 10 of 10 repeated runs.

### Follow-up candidates
_None_ besides those in `00-lead.md`.

## #27

### Scope
The repair changes no file of #27. The verdict of `07-reviewer.md` still applies.

### Findings
_None._

### Previous findings
_None._

### Checks run
Only the checks under *Whole run*.

### Follow-up candidates
_None_ besides those in `00-lead.md`.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 411 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 730 passed, `Tsundoku.Server.Tests` 235 passed, none failed or skipped.
- Not run: tests with `Category=Integration`, because Docker is not available (`docker info` fails). The repair changes no server, shared or data code; `07-reviewer.md` describes the substitute run for the state before it.

### Notes
- The scratch clone was outside the repository; the working tree was clean before this handover was written.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
