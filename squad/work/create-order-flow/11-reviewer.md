Role: reviewer
Commit: e0c2c6142dd3f3f01ed07dfe4e78e7045bf88638
Verdict: pass

## Scope
Repair delta against `121feaff080e2395185c0dbd7507b3359b4b98f3`: the merge of `origin/main` (`667b6e0`, `d8eb2df`) and the tests in `82eb433`. Base: `667b6e0`, which still is `origin/main`. The checkout is the head SHA, the working tree was clean, and the diff is what `10-implementer.md` describes. The repair did not grow beyond its findings. I also read the production code of the whole change again, because the merge touches the item title and the meaning of "overdue".

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._ Note 10 stays open, see below.

### The merge
- The code and the tests of the dashboard, `VolumeText.cs`, `OrderText.cs` and `OrderItemEntry.razor.cs` are identical to `main`.
- `SharedResources.resx` and `SharedResources.de.resx` have the same 240 keys, none twice. All texts of `main` are unchanged; the 13 additional keys are the ones of the plan.
- `VolumeText.GetTitle` gives the draft item the same title as `OrderText.FormatItemTitle` did. This deviation from the plan is listed and justified.
- The new reason for the default of the expected delivery date, in `docs/concept.md` and `OrderItemInput.cs`, agrees with the definition of "overdue" in the concept and in `DashboardOverview`. The behavior is still the one the maintainer decided.

### Criteria
All criteria of #26 still hold; the table in `09-reviewer.md` stays valid. I repeated both functional criteria in Chromium on the head SHA: one tap creates one order with volumes of three series, and the selection of the volume grid is prefilled.

## Previous findings
- #8: closed. `UnansweredOrderCannotBeChanged` fails if `CanSubmit` is removed from `ToggleVolume`, and also if it is removed from `RemoveItem`.
- #9: closed. `VolumeReceivedInMeantimeBlocksOrder` fails if the availability is removed from `GetControls`.
- #10: open, a note, left as it is by decision of the lead. Seen again at 1280 x 800 in both languages. It also occurs after a rejected order (the bar covers "Create order") and for an unconfirmed one (in German, it also touches "Remove"; both buttons are disabled then). Nothing is covered at the end of the page.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 431 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 235 passed, client 828 passed, none failed or skipped.
- Not run: the integration tests, because Docker is not available.
- Effectiveness of the tests: five single changes to the production code in a clone outside the repository, client tests only; all were detected. Three are named under #8 and #9. The other two are the title of the draft item without its series, and an expected delivery date for a volume released today.

### Layout in Chromium
Client published from a clone of the head SHA, 360 x 740 (touch) and 1280 x 800, each in `en` and `de`, light theme. Everything is in `/tmp/claude-0/s/038318435345/scratchpad/reviewer2/`, outside the repository (`stub.js`, `check.js`, `light.log`, `shots/`, `sheets/`).

The existing scripts:
- The stub of the previous reviewer serves the published files and covers a lost answer and a failed load. I added the change of order items, which the dashboard needs.
- The script of the previous reviewer checks more than the one of the implementer (left edge, cards, overlaps), so I built on it. I added the dashboard, the incomplete dates and vertically cut-off texts, and left out the label of the volume tile, whose shortening is existing behavior.
- The implementer's script now compares the shop suggestions, so that line can fail.

Result: 200 checks passed, 4 failed. All 4 are the same defect of the script: it expects at least three elements on a page, and the empty dashboard has two, the heading and the text. Its screenshots are correct. No error in the console, apart from the failed requests the stub causes on purpose, which the script ignores.

I looked at all 112 screenshots, on contact sheets (desktop reduced to 60 %):

| Page | States, each in all four combinations | Result |
|---|---|---|
| `/orders` | List with "New order" | No defect |
| `/orders/new` | Empty, untouched form submitted, more than 10 matches, no match, results with items, all errors, prefilled, rejected with an unavailable volume, unconfirmed, load failed | No defect apart from #10 |
| `/orders/{id}` | Created order, both edit forms | No defect |
| `/series/{id}` | Selection bar without and with a selection | No defect |
| `/` | Load failed, empty, only releases, only overdue deliveries, both, after a new order | No defect |

Behavior confirmed in all four combinations, in addition to the points in `09-reviewer.md`, which I ran again with the same result:
- A volume released today gets no expected delivery date, one released later does. After the order, it is under the releases of this week and not under the overdue deliveries.
- An order date with a deleted day is reported and nothing is sent; an expected delivery date with a deleted day is sent as blank.
- The entries of the dashboard open the volume and the order.

Not checked: the dark theme on this commit, other browsers, and the popup with the shop suggestions, which is not part of a screenshot (the list behind it is correct).

## Follow-up candidates
_None._
