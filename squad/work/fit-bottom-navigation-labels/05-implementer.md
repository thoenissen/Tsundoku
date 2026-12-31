Role: implementer
Commit: 93ee909a90637648787b6b01a006fe53d871f618
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Settings/SettingsPage.razor` | The paragraph with the version has the class `app-version` | Version text stays inside its card (maintainer answer in `00-lead.md`) |
| `src/Tsundoku.Client/wwwroot/css/app.css` | New rule `.app-version` with `overflow-wrap: anywhere` and a comment with the reason | Same |
| `tests/Tsundoku.Client.Tests/Features/Settings/SettingsPageTests.cs` | New test; the class is now `partial` for the generated regular expression | Same |

No UI text changed. The concept needs no change.

## Deviations from the plan
_None._ The fix follows the follow-up candidate in `01-planner.md`.

## Tests
- New: `SettingsPageTests.LongVersionWrapsInsideCard`. Before the fix it failed with `ElementNotFoundException : No elements were found that matches the selector '.card .app-version'`; with only the class added, it failed with `Assert.Single() Failure: The collection was empty` because the rule was missing. It passes now. It guards the class and the declaration; the Chromium check proves the layout.

## Checks run
- `dotnet tool run reihitsu-format --force -- <changed paths>`: `Formatted 0 of 1 file(s).`
- `dotnet tool run reihitsu-format --check`: `0 of 436 file(s) need formatting.`, exit code 0
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 864 passed, server 235 passed, 0 failed. The integration tests did not run, because Docker is not available.

### Chromium check
Two builds published with the source revision, before and after this fix; both contain the navigation change. The version is `1.0.0+0a1a6c613fd444bc581452f18cc2699a19e9a28c`. Stubbed API, blocked service workers, routes `/`, `/series`, `/scan`, `/orders`, `/settings`, mobile emulation below 768 pixels.

`/settings`, in pixels; the values are the same in German and English:

| Font | Width | Right edge of the card | Before: right edge of the text; page width; right edge of the navigation | After: the same |
|---|---|---|---|---|
| Inter | 360 | 344 | 440.7; 441; 441 | 319.4; 360; 360 |
| Inter | 390 | 374 | 440.7; 441; 441 | 349.0; 390; 390 |
| Roboto | 360 | 344 | 425.4; 425; 425 | 319.2; 360; 360 |
| Roboto | 390 | 374 | 425.4; 425; 425 | 354.9; 390; 390 |
| Inter | 767 | 751 | 502.1; 767; 767 | unchanged |
| Inter | 768 | 736 | 696.7; 768; side navigation | unchanged |
| Inter | 1280 | 1168 | 758.1; 1280; side navigation | unchanged |

After the fix the page cannot be scrolled sideways at any width, and the text also ends above the lower edge of its card.

Bottom navigation, over all five routes. Before this fix no label was cut off, but on `/settings` the last label ended beyond the screen ("edge" is negative):

| Font | Width | Language | Before: edge | After: cut off; gap; edge |
|---|---|---|---|---|
| Inter | 360 | de | -68.5 | none; 8.7; 4.3 |
| Inter | 360 | en | -60.2 | none; 25.3; 12.6 |
| Inter | 390 | de | -38.5 | none; 14.7; 7.3 |
| Inter | 390 | en | -30.2 | none; 31.3; 15.6 |
| Roboto | 360 | de | -52.2 | none; 12.7; 6.3 |
| Roboto | 360 | en | -44.3 | none; 28.3; 14.2 |
| Roboto | 390 | de | -22.2 | none; 18.7; 9.3 |
| Roboto | 390 | en | -14.3 | none; 34.3; 17.2 |

- Desktop, 768 and 1280 pixels, both languages: the boxes of all six navigation entries are identical before and after this fix.
- **Correction to `03-implementer.md`:** its script waited only for the active navigation entry, so it could measure the page width of `/settings` before the page content was rendered. The first run of this check exposed that. The script now waits for the heading and the version text. Repeated that way with the builds of `03-implementer.md` (without the source revision), all navigation values and page widths after the change are confirmed.
- Not measured: San Francisco.
- Scripts: `/tmp/claude-0/s/410928269256/scratchpad/impl2/check.js` (`NODE_PATH=$(npm root -g) node check.js <before wwwroot> <after wwwroot> <font directory>`), and `/tmp/claude-0/s/410928269256/scratchpad/impl2b/check.js` for the repetition. Both ended with `failures after the change: 0`.
- Screenshots: `/tmp/claude-0/s/410928269256/scratchpad/impl2/shots/<before|after>-[roboto-]<de|en>-<width>-<home|series|scan|orders|settings>.png`. Viewed: `before-de-360-settings.png` (the text leaves the card), `after-de-360-settings.png`, `after-en-390-settings.png` and `after-en-768-settings.png` (the text wraps inside the card, the navigation is complete).

## Repairs
_N/A._ The review in `04-reviewer.md` had no findings; this round adds the fix the maintainer asked for.

## Follow-up candidates
_None._
