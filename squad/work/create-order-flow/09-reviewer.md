Role: reviewer
Commit: 121feaff080e2395185c0dbd7507b3359b4b98f3
Verdict: pass

## Scope
Full review of `121feaff080e2395185c0dbd7507b3359b4b98f3` against `origin/main`. The checkout is this commit, the working tree was clean, and the diff is what `08-implementer.md` describes. #26 was read through the API; it has no comments.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 8 | note | `CreateOrderPage.razor.cs`, `ToggleVolume` and `RemoveItem` | No test covers the `CanSubmit` checks, the second deviation in `08-implementer.md`: with either check removed, all 785 client tests pass. In the browser, the disabled `fieldset` blocks the same taps once it is rendered, and that is tested. | A test that taps a tile and "Remove" while the order is unanswered |
| 9 | note | `CreateOrderPage.razor.cs`, `GetControls` | No test covers the availability of the items as part of the controls: without it, all 785 client tests pass. It locks the buttons when an item gets marked and the ones below it move down. | Assert in `VolumeReceivedInMeantimeBlocksOrder` that "Remove" is disabled right after the pull |
| 10 | note | `.action-bar` on `/orders/new`, 1280 x 800 | After the submission of the untouched form, the bar covers "Create order" and part of "Select at least one volume." until the user scrolls. The bar and its position are the ones of the existing pages, and at the end of the page nothing is covered. The implementer reports it too. | None for this run |

Finding numbers continue after the plan reviews (1 to 7).

### Criteria
| Criterion | Result |
|---|---|
| Volumes from three series are set to `Ordered` | Holds. `OrderWithVolumesOfThreeSeriesIsCreated`; the existing `OrderCommandApiTests.OrderingSetsVolumesToOrdered` covers the server. Repeated in Chromium with one tap: one command with three items. |
| Ordering from the volume grid prefills the volumes | Holds. `SelectedVolumesAreOrdered`, `SelectionOfVolumeGridIsPrefilled`; repeated in Chromium. |
| English | Holds. |
| Formatter, warnings, tests | Holds, see "Checks run". |
| Texts in `en` and `de` | Holds. All 13 keys are in both files, and no UI text is hard-coded. |

The maintainer's five answers in `00-lead.md` are implemented. The deviations from the plan are listed and justified. `docs/concept.md` and `docs/architecture.md` agree with the code.

## Previous findings
_N/A._

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 425 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 235 passed, client 785 passed, none failed or skipped.
- Not run: the integration tests, because Docker is not available. They cover the changed `OrderCommandHandler.CheckVolume`, which I only read: its behavior is the same.
- Effectiveness of the tests: 19 single changes to the production code in a clone outside the repository, client tests only. 16 were detected, among them `novalidate`, `OnChanged`, the order of the item IDs, the replaced history entry, the opened order after a lost answer, the filter of the picker, the defaults, and the lock after an invalid submission. The other 3 are findings 8 (two changes) and 9.

### Layout in Chromium
Client published from the head SHA, 360 x 740 (touch) and 1280 x 800, each in `en` and `de`. Everything is in `/tmp/claude-0/s/038318435345/scratchpad/reviewer/`, outside the repository (`stub.js`, `check.js`, `shots/`).

The implementer's scripts:
- The stub returns valid data and applies `CreateOrder`. It serves `app.css` from the working tree instead of the published client; both files are identical at this commit.
- The script finds content beyond the right edge and cut-off button texts, but no overlaps, no content beyond the left edge or outside a card, and no other cut-off texts. Its line "suggestions" can never fail.
- I therefore used the stub with the published `app.css` and an additional mode for a lost answer, and wrote a script of my own that checks these points too.

Result of my run: 116 checks passed, 16 reported the same thing, the label "Sonderband Jubiläumsausgabe" shortened to two lines in a volume tile. This is the existing `line-clamp` of the tile, which this change does not touch, so it is no finding. No error in the console.

I looked at screenshots of `/orders`, `/orders/new`, `/series/{id}` with the selection bar, and `/orders/{id}` with both edit forms in all four combinations. For `/orders/new` this includes: empty, untouched form submitted, more than 10 matches, no match, results with items, all errors, prefilled, rejected with an unavailable volume, unconfirmed, load failed. I found no layout defect apart from the note 10. Of the desktop width, I did not open some additional screenshots of states already seen: the viewport ones with all errors and with the rejected order, the full page with the selection, and the lower ends of the edit form, the prefilled and the unconfirmed page.

Behavior confirmed in all four combinations:
- The untouched form shows the errors of the page and sends nothing.
- The enter key in the search or in a price sends nothing.
- A double click on "Order selected" opens the page without errors or lost items, and one on "Remove" removes one item.
- "Try again" sends the same command, and going back leads to the series.
- An order whose answer was lost after it was stored is opened.
- Both earlier shops are suggested, the latest first. The popup of the browser was not seen.

The script also ran in the dark theme with the same result; I looked at four of these screenshots only. Not checked: other browsers, and partly entered dates, for which I rely on the implementer's run.

## Follow-up candidates
_None._
