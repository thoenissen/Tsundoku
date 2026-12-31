Role: planner
Commit: a0990f080620d881301711b189acdb9dc241921a
Verdict: plan ready

## Goal

On a phone, every entry of the bottom navigation shows its whole label with a visible gap to the next one, in German and English, from a width of 360 pixels. Today the five entries get equal widths, so "Bestellungen" and "Einstellungen" are cut off at 360 pixels while the shorter labels next to them have room to spare. The wording, the font size, the icons and the height of the bar stay as they are. The side navigation on the desktop does not change.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| No label is cut off or touches the next one at 360 and 390 pixels, in German and English | `flex: 1 1 auto` on `.app-nav__item` in `src/Tsundoku.Client/wwwroot/css/app.css` | Chromium check (see *Tests*) proves the layout; `NavigationStyleTests.BottomNavigationEntriesAreSizedByTheirLabels` guards the rule |
| Code, comments and documentation are in English | The implementer writes only English | Review |
| `reihitsu-format` applied, build without warnings, tests passing | Commands of `AGENTS.md` | Format check, build and test run by implementer and reviewer; CI |
| Changed UI texts exist in `en` and `de` | No text changes | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages` |
| Scope: side navigation on the desktop unchanged | The rule in `@media (min-width: 48rem)` sets `flex: none` for the entries and so overrides the changed declaration | Chromium check: boxes of all entries at 768 and 1280 pixels are identical before and after |

## Approach

One declaration changes, in the base rule `.app-nav__item` of `src/Tsundoku.Client/wwwroot/css/app.css` (the one outside the media query):

- `flex: 1;` becomes `flex: 1 1 auto;`.

`flex: 1` has a basis of 0, so every entry gets a fifth of the bar (72 pixels at 360), whatever its label needs. With the basis `auto`, an entry starts at the width of its label and the remaining space is shared equally. The whole bar is still covered by tappable entries.

Decisions:

- **Distribute the width by content** instead of a smaller font or shorter German words. The labels fit the bar in total; only the equal split cuts them. This keeps wording and legibility. Equal widths would need a font below 10 pixels for "Einstellungen" to fit with a gap.
- **Keep `min-width: 0` and the ellipsis of `.app-nav__item span`.** They do nothing from 360 pixels, and below that, or with an unusually wide system font, they still keep the bar inside the screen.
- **No change to `NavigationMenu.razor`** and none to the media query.
- A short CSS comment above the rule may state the reason: the entries share only the space their labels leave, because equal widths cut off long labels.

Measured while planning, with the published client, a stubbed API, and the changed declaration injected into the stylesheet response (font Inter, which the sandbox resolves `system-ui` to). Each value is the smallest gap between two labels over `/`, `/series`, `/scan`, `/orders` and `/settings`:

| Width | Language | Before | After |
|---|---|---|---|
| 360 | de | "Bestellungen" and "Einstellungen" cut off, gap 0 | nothing cut off, 8.7 px |
| 360 | en | nothing cut off, 11.8 px | nothing cut off, 25.3 px |
| 390 | de | nothing cut off, 2.2 px | nothing cut off, 14.7 px |
| 390 | en | nothing cut off, 17.8 px | nothing cut off, 31.3 px |
| 767 | de / en | 77.5 / 93.2 px | 90.1 / 106.7 px |
| 768, 1280 | de, en | | boxes of all six entries identical to before |

A static page with the real stylesheet and other installed fonts gave, at 360 pixels in German, 11.3 px with Liberation Sans (metrics of Arial) and 3.1 px with DejaVu Sans (much wider than phone system fonts), nothing cut off in either.

## Data and migrations

_None._

## Localization and configuration

_None._ The existing `Navigation.*` texts stay.

## Concept and documentation

_None._ Chapter 10 of `docs/concept.md` and `docs/architecture.md` say only that phones have a bottom navigation, which stays true.

## Tests

1. **Reproduction first, automated:** new class `NavigationStyleTests` in `tests/Tsundoku.Client.Tests/Layout/NavigationStyleTests.cs`, with one fact `BottomNavigationEntriesAreSizedByTheirLabels`. It reads `wwwroot/css/app.css` through `RepositoryPaths.ClientSourceDirectory`, takes the `.app-nav__item` rule that starts at the beginning of a line (the one in the media query is indented), and asserts that it declares `flex: 1 1 auto`. It fails on the current stylesheet. Use `[GeneratedRegex]` in a partial class, as `SharedResourcesTests` does, and accept any line ending.
   Its limit: bUnit has no layout engine, so the test guards the declaration and cannot prove that labels fit. A layout test in the suite would need a browser as a new test dependency, which `00-lead.md` rules out.
2. **Chromium check, before and after the change** (scripts and screenshots outside the repository, results in the handover):
   - Publish the client with `dotnet publish src/Tsundoku.Client -c Release -p:IncludeSourceRevisionInInformationalVersion=false -o <temp>` and serve its `wwwroot` with a fallback to `index.html`. The property matches the published image, see *Notes*.
   - Block service workers, set `localStorage["tsundoku.culture"]` to `de` or `en`, and stub `GET /api/account/me` (`id`, `displayName`, `culture`, the same culture, otherwise the app reloads) and `GET /api/sync/changes` (`series`, `editions`, `volumes`, `orders`, `orderItems` as arrays, `cursor`, `timeZone`).
   - Widths 360 and 390 (phone), 767 and 768 (both sides of the breakpoint), 1280 (desktop), each in `de` and `en`, on `/`, `/series`, `/scan`, `/orders` and `/settings`. Every entry has to be the active one once, because the active label is semibold and therefore wider.
   - Assert on phones: five visible entries; for every label `scrollWidth <= clientWidth`; the gap between neighboring labels is at least 8 px at 360 and 390; no label reaches beyond the screen. Assert from 768: six entries whose boxes equal the ones before the change.
   - Look at screenshots of at least 360 and 1280 pixels in both languages.
   - The script used while planning is `/tmp/claude-0/s/410928269256/scratchpad/nav/app-check.js` (`NODE_PATH=$(npm root -g) node app-check.js <wwwroot> before`). It only prints its measurements; `before` serves the stylesheet as published, `after` injects the planned declaration.
3. Existing `MainLayoutTests.NavigationLinksToMainAreas` stays unchanged and green.

## Out of scope

- Widths below 360 pixels: the issue starts at 360. At 320 pixels nothing is cut off in German with Inter, but the gap is only 0.7 px.
- Wording of the labels, the entries themselves, and the side navigation.

## Open questions

_None._ The issue settles what the user has to see, and the chosen approach leaves texts and font size alone.

## Notes

- Consequences of the approach: the entries no longer have equal widths (the narrowest is 58 px in German and 54 px in English at 360, and all are as tall as the bar), and an icon moves by at most 2.4 px when another entry becomes active, because the active label is semibold.
- The fonts of real phones (Roboto, San Francisco) are not installed in the sandbox, so they were not measured. A check that names `Roboto` silently measures a fallback font.
- `/settings` in a build from a git checkout is wider than a phone: the version contains the commit hash (`1.0.0+<40 characters>`), which does not wrap and stretches the page to 441 px. With mobile emulation the fixed bar becomes 441 px wide too, and its last label ends outside the screen. The published image is not affected, because `.dockerignore` excludes `.git` and the version is then `1.0.0`. With that text, all labels end inside the screen at 360 and 390 with mobile emulation. This is why the check publishes without the source revision.
- `docker info` fails in the sandbox: run the tests with `--filter "Category!=Integration"`.

## Revision

_N/A._

## Follow-up candidates

- **Wrap a long version on the settings page.** `src/Tsundoku.Client/Features/Settings/SettingsPage.razor` shows the informational version in a plain `<p>` without `overflow-wrap`. In a build from a git checkout it contains the commit hash, so at 360 and 390 pixels the text leaves its card, the page scrolls sideways (441 px), and on a phone the bottom navigation reaches beyond the screen. Images built with the `Dockerfile` do not show it. `overflow-wrap: anywhere` on the text would fix it.
