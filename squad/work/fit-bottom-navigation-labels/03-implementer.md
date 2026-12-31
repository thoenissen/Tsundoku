Role: implementer
Commit: 20f81c703ca11614906ed16fba7a522e294bb9b3
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/wwwroot/css/app.css` | `.app-nav__item` outside the media query: `flex: 1` became `flex: 1 1 auto`; a comment above the rule states the reason | No label cut off or touching the next one |
| `tests/Tsundoku.Client.Tests/Layout/NavigationStyleTests.cs` | New test that guards the declaration | Same |

No UI text changed. The concept needs no change.

## Deviations from the plan
_None._

## Tests
- New: `NavigationStyleTests.BottomNavigationEntriesAreSizedByTheirLabels`. Before the fix it failed with `Assert.Matches() Failure: Pattern not found in value`, the value containing `flex: 1;`. It passes now. It guards the declaration only; the Chromium check below proves the layout.

## Checks run
- `dotnet tool run reihitsu-format --force -- <both changed paths>`: `Formatted 0 of 1 file(s).`
- `dotnet tool run reihitsu-format --check`: `0 of 436 file(s) need formatting.`, exit code 0
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 863 passed, server 235 passed, 0 failed. The integration tests did not run, because Docker is not available.

### Chromium check
Two builds of the client, published from the tree before and after the change with `-p:IncludeSourceRevisionInInformationalVersion=false`, served with a stubbed API and blocked service workers. Routes `/`, `/series`, `/scan`, `/orders`, `/settings`, so that every phone entry is active once. Mobile emulation below 768 pixels.

"Gap" is the smallest distance between two neighboring label texts over all routes, "edge" the smallest distance of an outer label to the edge of the screen (negative: beyond it). Both use the fractional width of the text (DOM `Range`); a label counts as cut off when its text is more than 0.05 px wider than its box or `scrollWidth > clientWidth`. Before the change, a cut-off text is measured at its full width, hence the negative values.

| Font | Width | Language | Before: cut off; gap; edge | After: cut off; gap; edge |
|---|---|---|---|---|
| Inter | 360 | de | Bestellungen, Einstellungen; -3.7; -6.5 | none; 8.7; 4.3 |
| Inter | 360 | en | none; 11.8; 4.3 | none; 25.3; 12.6 |
| Inter | 390 | de | Einstellungen; 2.2; -0.5 | none; 14.7; 7.3 |
| Inter | 390 | en | none; 17.8; 7.3 | none; 31.3; 15.6 |
| Inter | 767 | de | none; 77.5; 37.5 | none; 90.1; 45.0 |
| Inter | 767 | en | none; 93.2; 45.0 | none; 106.7; 53.3 |
| Roboto | 360 | de | Einstellungen; 1.0; -0.9 | none; 12.7; 6.3 |
| Roboto | 360 | en | none; 15.9; 7.0 | none; 28.3; 14.2 |
| Roboto | 390 | de | none; 7.0; 2.6 | none; 18.7; 9.3 |
| Roboto | 390 | en | none; 21.9; 10.0 | none; 34.3; 17.2 |

- Inter is what the sandbox resolves `system-ui` to. Roboto was served as a web font (weights 400 and 600, both `loaded`). San Francisco was not measured.
- Phones: five entries on every route, and no page is wider than the screen.
- Desktop, 768 and 1280 pixels, German and English: six entries, and all their boxes are identical before and after on all five routes.
- Script: `/tmp/claude-0/s/410928269256/scratchpad/impl/check.js`, run as `NODE_PATH=$(npm root -g) node check.js <before wwwroot> <after wwwroot> <font directory>`. It ended with `failures after the change: 0`.
- Screenshots: `/tmp/claude-0/s/410928269256/scratchpad/impl/shots/<before|after>-[roboto-]<de|en>-<width>-<home|series|scan|orders|settings>.png`. Viewed: `after-de-360-settings.png`, `after-en-360-orders.png`, `after-de-1280-orders.png`, `after-en-1280-settings.png`; all labels complete and separated.

## Repairs
_N/A._

## Follow-up candidates
_None_ beyond the one in `01-planner.md`.
