Role: implementer
Commit: 82eb4332bc28c07b42aeb8bc06aaf985b3e0beb0
Verdict: done

This round merges `origin/main` (`667b6e0`, the dashboard) as `d8eb2df` and adds the tests for notes 8 and 9 of `09-reviewer.md` as `82eb433`. `08-implementer.md` stays valid for everything not named here.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Orders/OrderItemEntry.razor.cs` | Conflict: both sides had extracted the title of the item. The version of `main`, `VolumeText.GetTitle`, is used; both had the same result | Merge |
| `Features/Orders/OrderText.cs`, `OrderDraftItemEntry.razor.cs` | Merged without a conflict, but `OrderText.FormatItemTitle` duplicated `VolumeText.GetTitle`. It is removed, so `OrderText.cs` equals `main`, and the draft item uses `GetTitle` | Merge |
| `wwwroot/css/app.css`, `SharedResources.resx`, `SharedResources.de.resx` | Conflict: both sides added entries at the same place; all are kept, no key exists twice | Merge |
| `docs/concept.md`, `Features/Orders/OrderItemInput.cs` (comment) | `main` defines a delivery as overdue if its expected date is before today. The reason for the default of the expected delivery date said that every released volume would be overdue at once, which is wrong for a release today. Reworded; the behavior stays as the maintainer decided | Merge |
| `tests/Tsundoku.Client.Tests/Features/Orders/CreateOrderPageTests.cs` | See "Tests" | Notes 8 and 9 |

The dashboard code of `main` is unchanged.

## Deviations from the plan
- The item title is in `VolumeText.GetTitle` instead of `OrderText`, because `main` already has it there.

## Tests
- `UnansweredOrderCannotBeChanged` (new, note 8): after the lock has ended, a tap on a tile and one on "Remove" change nothing while the order is unanswered.
- `VolumeReceivedInMeantimeBlocksOrder` (extended, note 9): "Remove" is disabled for both items right after the pull that marks the first one.
- Checked with three temporary changes to `CreateOrderPage.razor.cs`, since reverted. Without `CanSubmit` in `ToggleVolume`, and without it in `RemoveItem`, the first test fails; without the availability in `GetControls`, the second one fails.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 431 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 235 passed, client 828 passed, none failed.
- Not run: the integration tests, because Docker is not available.

### Layout check in Chromium
Client published from `82eb433`, 360 x 740 (touch) and 1280 x 800, each in `en` and `de`, light theme. The files are in `/tmp/claude-0/s/038318435345/scratchpad/implementer/`; the commands are the ones in `08-implementer.md`. The stub now serves the published `app.css`, and the line "suggestions" of the script compares the list, so that it can fail.

Result: 128 checks passed, 0 failed, no error in the console. The script checks for content beyond the right edge and cut-off button texts. I looked at a selection of the screenshots, not at every combination, and found no defect.

- All states of `/orders/new`, `/series/{id}`, `/orders` and `/orders/{id}` listed in `08-implementer.md` were run again with the same behavior.
- Dashboard: renders correctly without entries and with both sections, in all four combinations by the script; seen in all four with entries, and on the phone in German without.
- Both features together: an order created for a volume released today appears under the releases of this week and not under the overdue deliveries.

Not checked: the dark theme and other browsers. Note 10 is unchanged.

## Repairs
- 8: fixed, `UnansweredOrderCannotBeChanged`.
- 9: fixed, `VolumeReceivedInMeantimeBlocksOrder`.
- 10: left as it is, as instructed.

## Follow-up candidates
_None._
