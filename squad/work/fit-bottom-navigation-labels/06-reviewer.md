Role: reviewer
Commit: e33b0b89e13432e09bd9eeb82e77314b3550e0e5
Verdict: pass

## Scope
Head `e33b0b89e13432e09bd9eeb82e77314b3550e0e5`, base `origin/main` at `f241e81b4f24531b117cca8b044926c81c9f2349` (also the merge base); full review of the whole change, including the settings page fix. Outside `squad/work/` the diff touches `SettingsPage.razor`, `app.css`, `SettingsPageTests.cs` and the new `NavigationStyleTests.cs`, as `03-implementer.md` and `05-implementer.md` say.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings
_N/A._ `04-reviewer.md` had no findings.

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 436 file(s) need formatting.`, exit code 0
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 864 passed, server 235 passed, 0 failed, 0 skipped. The integration tests did not run, because Docker is not available; the change does not reach the server or the database.
- New tests without the change (in a clone outside the repository):
  - With the stylesheet of `origin/main`, `BottomNavigationEntriesAreSizedByTheirLabels` fails (`Pattern not found in value`) and `LongVersionWrapsInsideCard` fails (`The collection was empty`).
  - With only `SettingsPage.razor` of `origin/main`, `LongVersionWrapsInsideCard` fails (`No elements were found that matches the selector '.card .app-version'`).
  - Both guard the declarations and the class. No automated test proves the layout, as the plan states and `00-lead.md` accepts; the Chromium check below proves it.
- Read: the version is shown only on the settings page, and `.app-version` is used only there. `.app-nav__item` is used only by `NavigationMenu.razor`; the rule from 48rem sets `flex: none` later with the same specificity. No existing test was changed or weakened. No UI text changed. `docs/concept.md` (chapter 10) and `docs/architecture.md` remain true. No deviation from the plan; the settings page fix is the one the maintainer asked for.

### Chromium check
Own script. Builds of `origin/main` and the head SHA, each published from its own clone **with** the source revision in the version (head: `1.0.0+e33b0b89e13432e09bd9eeb82e77314b3550e0e5`), served with a stubbed API (`/api/account/me`, `/api/sync/changes` with an empty collection) and blocked service workers. Mobile emulation below 768 pixels. Widths 360, 390, 767, 768 and 1280, each in German and English. Nine routes: `/`, `/series`, `/scan`, `/orders`, `/settings`, `/suggestions`, `/series/new`, `/orders/new`, `/settings/system`. The script waits for the heading, and on `/settings` for the version text, before it measures.

**`/settings`**, in pixels; the values are the same in German and English:

| Font | Width | Right edge of the card | `origin/main`: right edge of the text; page width; right edge of the navigation | Head: the same |
|---|---|---|---|---|
| Inter (`system-ui`) | 360 | 344 | 436.4; 436; 436 | 319.0; 360; 360 |
| Inter | 390 | 374 | 436.4; 436; 436 | 356.4; 390; 390 |
| Inter | 767 | 751 | 497.9; 767; 767 | 522.4; 767; 767 |
| Inter | 768 | 736 | 692.4; 768; side navigation | 716.9; 768; side navigation |
| Inter | 1280 | 1168 | 753.9; 1280; side navigation | 778.4; 1280; side navigation |
| Roboto (web font) | 360 | 344 | 423.6; 424; 424 | 326.2; 360; 360 |
| Roboto | 390 | 374 | 423.6; 425; 425 | 353.2; 390; 390 |
| Roboto | 767 | 751 | 481.4; 767; 767 | 490.9; 767; 767 |
| Roboto | 768 | 736 | 679.6; 768; side navigation | 689.1; 768; side navigation |
| Roboto | 1280 | 1168 | 737.4; 1280; side navigation | 746.9; 1280; side navigation |

The two builds contain different commit hashes, so their text widths differ where nothing wraps. At 767, 768 and 1280 the version takes as many lines as on `origin/main`. On the head, the text also ends above the lower edge of its card at every width.

**Bottom navigation**, over all nine routes. "Gap" is the smallest distance between two neighboring label texts, "edge" the smallest distance of an outer label to the edge of the screen (negative: beyond it), both from fractional text widths (DOM `Range`). Cut off means that the text is more than 0.05 px wider than its box.

| Font | Width | Language | `origin/main`: cut off; gap; edge | Head: cut off; gap; edge |
|---|---|---|---|---|
| Inter | 360 | de | Bestellungen, Einstellungen; -3.7; -71.6 | none; 8.7; 4.3 |
| Inter | 360 | en | none; 11.8; -56.2 | none; 25.3; 12.6 |
| Inter | 390 | de | Einstellungen; 2.2; -41.6 | none; 14.7; 7.3 |
| Inter | 390 | en | none; 17.8; -26.2 | none; 31.3; 15.6 |
| Inter | 767 | de | none; 77.5; 37.5 | none; 90.1; 45.0 |
| Inter | 767 | en | none; 93.2; 45.0 | none; 106.7; 53.3 |
| Roboto | 360 | de | Einstellungen; 1.0; -58.0 | none; 12.7; 6.3 |
| Roboto | 360 | en | none; 15.9; -43.9 | none; 28.3; 14.2 |
| Roboto | 390 | de | none; 7.0; -28.9 | none; 18.7; 9.3 |
| Roboto | 390 | en | none; 21.9; -14.8 | none; 34.3; 17.2 |
| Roboto | 767 | de | none; 82.4; 40.3 | none; 94.1; 47.0 |
| Roboto | 767 | en | none; 97.3; 47.7 | none; 109.7; 54.9 |

- Phones, head: five entries on every route, the bar ends at the edge of the screen, every label lies inside the bar vertically.
- Every width, head: no page is wider than the screen or scrolls sideways.
- Desktop, 768 and 1280 pixels, both languages and fonts: six entries, no label cut off, and the boxes of all entries on all nine routes are identical to `origin/main`.
- No page errors. The script ended with `head failures 0`.
- Not measured: San Francisco, which is not available here, and pages filled with data.
- Viewed screenshots of the head: `/settings` in German at 360, 390 and 768 and in English at 360 and 1280, and `/orders` in English at 390. The version wraps inside its card, and all labels are complete and separated. The `origin/main` screenshot of `/settings` in German at 360 shows the version leaving its card and the navigation missing from the visible area.
- Script and screenshots: `/tmp/claude-0/s/410928269256/scratchpad/final2/verify2.js` and `/tmp/claude-0/s/410928269256/scratchpad/final2/shots/`.

## Follow-up candidates
_None._
