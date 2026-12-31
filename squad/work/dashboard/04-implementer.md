Role: implementer
Commit: 802ccd6b2a1f6daa3a484aecaece5c6e5588feed
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Dashboard/DashboardOverview.cs` | New: selects and sorts the releases of the week and the overdue deliveries | Computed from the client store |
| `src/Tsundoku.Client/Features/Dashboard/DashboardPage.razor(.cs)` | Replaces the placeholder: loading and failure states, both sections, text if there is nothing. Recomputes on `Store.Changed` | Computed from the client store; empty sections |
| `src/Tsundoku.Client/Features/Dashboard/DashboardSection.razor(.cs)` | New: heading with free content | Scope: extensible section structure |
| `src/Tsundoku.Client/Features/Dashboard/DashboardVolume.razor(.cs)` | New: entry with cover, title, edition and further lines | Computed from the client store |
| `src/Tsundoku.Client/Features/Volumes/VolumeText.cs`, `src/Tsundoku.Client/Features/Orders/OrderItemEntry.razor.cs` | Title "Series – Volume n" moved to `VolumeText.GetTitle` and shared | Refactoring of the plan |
| `src/Tsundoku.Client/wwwroot/css/app.css` | Distance between two dashboard sections | Layout |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `SharedResources.de.resx` | Five `Dashboard.*` keys with the texts of the plan | Texts in `en` and `de` |
| `docs/concept.md` | 7.1: rules for "released this week" and "overdue"; 10: behavior of the two sections on `/` | Documentation |

Notes of the plan review:
1. The page renders the lists. Releases are keyed by volume ID, overdue deliveries by item ID; `VolumeOverdueInSeveralOrdersIsShownPerOrder` renders one volume with two overdue items.
2. `ReleaseShowsValues` asserts the `src` of the cover, `OverdueDeliveryShowsValues` the missing `img` and the empty cover box.
3. `OverdueDeliveriesAreSorted` has entries with the same date and covers series title and number.

## Deviations from the plan
- The label is tested in its own test, `LabelReplacesNumber`, instead of within `ReleaseShowsValues`; the volume without a release date is `VolumeWithoutReleaseDateIsNoRelease`.
- The tests were written together with the code and first run after it, not before it.

## Tests
- New: `tests/Tsundoku.Client.Tests/Features/Dashboard/DashboardOverviewTests.cs` and `DashboardPageTests.cs` with all tests the plan names, plus the ones above.
- Changed: none. `PageTests` and `OrderDetailPageTests` pass unchanged.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 417 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 772 passed, server 235 passed, 0 failed, 0 skipped. The integration tests did not run because Docker is not available.

### Layout check
Published client in Chromium against a stubbed API, with the Content Security Policy of the server; service worker blocked. `/` with both sections filled (4 releases, 5 overdue deliveries; long titles, a long word, long edition and shop names, entries with and without a cover, one volume in two orders) and without entries, each in `de` and `en`. Widths: 320 and 390 (phone), 768 (breakpoint, dark theme) and 1280 (desktop). All 16 combinations:

- Horizontal overflow of the document: 0 px. No element of the content is wider than its box or passes the right edge.
- Scrolled to the end, the last entry ends 16 px above the bottom navigation (320, 390) or 32 px above the lower edge (768, 1280).
- One column at 320, 390 and 768, three at 1280. All covers loaded. No console errors, so no policy violations.
- A tap on the first release opened `/volumes/{id}`, on the first overdue delivery `/orders/{id}`.
- Looked at every screenshot, most of them scaled down on contact sheets: nothing cut off or overlapping in the content. No correction was needed. In a grid row, cards are as tall as the tallest one, as in the other lists.

Files in `/tmp/claude-0/s/827333206625/scratchpad/layout` (`deviceScaleFactor` 2): `dashboard-filled-<320|390|768|1280>-<de|en>.png` (top), `dashboard-filled-<320|390|768|1280>-<de|en>-end.png` (scrolled to the end), `dashboard-empty-<320|390|768|1280>-<de|en>.png`; contact sheets `sheet-<320|390|768|1280>.png`; script with the stub `check.js`.

## Repairs
_N/A._

## Follow-up candidates
- Existing and cosmetic: at a width of 320 px the German labels "Bestellungen" and "Einstellungen" of the bottom navigation are cut off with an ellipsis; at 390 px they fit but nearly touch (`.app-nav__item` in `app.css`).
