Role: reviewer
Commit: d196ba4685fcf0fc147611325b41d344a6d859c2
Verdict: #25: findings; #27: pass

Finding numbers continue from `05-plan-reviewer.md` and count across both issues.

## #25

### Scope
Full review of `d196ba4` against `origin/main` (`8c7f1e3`, also the merge base). The checkout is the named head, and the diff is what `06-implementer.md` describes.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 9 | blocking (missing test) | `src/Tsundoku.Client/Features/Orders/OrderItemForm.razor.cs`, `_item` and `SubmitAsync`; `tests/Tsundoku.Client.Tests/Features/Orders/OrderDetailPageTests.cs`, `ItemIsEdited` | The code is correct, but no test covers the behavior its remarks describe: the command carries the version with which the form was opened. With `OrderCommands.UpdateItem(Item, ...)` instead of `_item`, all client tests still pass. The effect of that regression: user A opens the form of an item in version 7, user B changes the item to version 9, A saves. The command then carries 9 instead of 7, and the server applies it over B's change without recognizing the conflict. The same behavior is tested for `OrderForm` (`OrderIsEdited`) and for the form of a volume (`VolumeDetailPageTests`). | In `ItemIsEdited` or in a test of its own: store the item with version 9 while the form is open, pull, submit, and expect `BaseVersion` 7. A probe of this kind passed on the current code and failed (expected 7, actual 9) with the changed line. |
| 10 | note | `src/Tsundoku.Client/Features/Orders/OrderDetailPage.razor.cs`, `GetControls` | `Order?.Url != null`, which the implementer added beyond the plan, has no test: without it, all client tests still pass. The addition is right, because the shop link moves the buttons below it; the lock itself is tested. | A test like `ChangeOfOtherItemLocksCommands` in which another user adds the address. |
| 11 | note | `OrderListPage.razor.cs`, `GetTotal`; `OrderDetailPage.razor.cs`, `GetValues` | Both format the total price and its mark for missing prices with the same rule. | One shared helper, if the files are changed anyway. |
| 12 | note | `src/Tsundoku.Client/wwwroot/css/app.css`, `.volume-values` | On the order page the list of values is the first element of its card, so its top margin of 1rem adds to the padding: the space above the values is twice as large as below. | Remove the margin for this list. |

### Previous findings
_N/A._

### Checks run
- Criteria: "completed" and "cancelling follows 7.1" hold in the code and are proved by the tests the plan names. The rule for cancelling is the same on the server and in `CommandProjection`.
- Plan: every deviation listed by the implementer is justified. No other deviation found.
- Security: no new endpoint; the address is limited to `http` and `https` on both sides by the one rule in `OrderUrl`, whose behavior equals the former one of `SyncCommandValidator`; the link has `rel="noopener noreferrer"`.
- Texts: the keys and texts match the plan in `en` and `de`.
- Mutations, each run against all client tests in a scratch clone. Detected: items left out of `GetControls`; the confirmation staying open after a delivery; cancelled items counted as open; `OrderForm` using the current version; "pre-ordered" before "cancelled"; the order history sorted the other way; deleted items in `GetOrderItemsOfVolume`; the list not following the store; the link without `rel`. Not detected: findings 9 and 10.

### Follow-up candidates
- Forms, already on `main`: after a failed validation, the first tap on "Save" can have no effect. Reproduced in Chromium (375 px wide) in the form of a volume, and in the new form of an order, which follows the same pattern: enter an invalid ISBN, save, correct the ISBN, tap "Save" without leaving the field first. Leaving the field renders the form and removes the error text, "Save" moves up by 54 px between press and release, and no click arrives. A second tap saves. Nothing is lost.

## #27

### Scope
As for #25.

### Findings
_None._

### Previous findings
_N/A._

### Checks run
- Criterion: nothing is stored, and the date is derived at every rendering. In Chromium with the time zone `America/Los_Angeles`, on 2026-12-24 at about 16:00 UTC, a volume released on 2026-12-25 was "Pre-ordered" with the configured zone `Europe/Berlin` and "Ordered" with `Pacific/Kiritimati`. So the zones are also resolved in WebAssembly.
- Badge: seen in the volume grid, on the order page and tested on the volume page (`PreOrderedVolumeIsMarked`).
- Answer to Q4: the feed returns only the value of the time zone; concept 6.2, 7.1, 9 and 10 and `docs/architecture.md` agree with the code.
- Mutations, all detected: release date itself counted as pre-ordered; configured zone ignored; text of tile and volume page without the pre-order.

### Follow-up candidates
_None_ besides those in `00-lead.md`.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 410 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 729 passed, `Tsundoku.Server.Tests` 235 passed, none failed or skipped.
- Integration tests: Docker is not available, so the regular run did not include them. In a scratch clone, with `PostgreSqlFixture` pointed at a local PostgreSQL 16, 188 passed and none failed, including the new and changed ones in `ChangeFeedApiTests` and `ChangeFeedServiceTests`. This is no replacement for CI, which uses PostgreSQL 19. Not run at all: the tests under `Deployment` and `PostgreSqlContainerTests`, which need containers.
- Browser: the published client in Chromium against a stub of the API, not against the real server. List, filter, editing an order and an item, cancelling with a double tap on the first button, order history and grid work at 375 px; the order page was also viewed at 1200 px. No page is wider than the screen. List, order page, volume page and grid were also opened in German.
- Hygiene: no `TODO`, no issue number in source, no change outside the scope.

### Notes
- The scratch clone and the local database were outside the repository; the working tree was clean before this handover was written.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
