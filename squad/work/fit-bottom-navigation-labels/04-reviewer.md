Role: reviewer
Commit: 271fbaf3d45701f296bb81fdb55758bd9ead2890
Verdict: pass

## Scope
Head `271fbaf3d45701f296bb81fdb55758bd9ead2890`, base `origin/main` at `f241e81b4f24531b117cca8b044926c81c9f2349` (also the merge base); full review. Outside `squad/work/` the diff touches `src/Tsundoku.Client/wwwroot/css/app.css` and the new `tests/Tsundoku.Client.Tests/Layout/NavigationStyleTests.cs`, as `03-implementer.md` says.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings
_N/A._

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 436 file(s) need formatting.`, exit code 0
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 863 passed, server 235 passed, 0 failed, 0 skipped. The integration tests did not run, because Docker is not available; the change does not reach the server or the database.
- New test against the stylesheet of `origin/main` (in an exported copy outside the repository): `BottomNavigationEntriesAreSizedByTheirLabels` fails with `Assert.Matches() Failure: Pattern not found in value`, the value containing `flex: 1;`. It guards the declaration only; no automated test proves the layout, as the plan states and `00-lead.md` accepts. The Chromium check below proves it.
- Read: `.app-nav__item` is used only by `NavigationMenu.razor`; the rule from 48rem sets `flex: none` later with the same specificity. The CSS comment describes the rule. No UI text changed. `docs/concept.md` (chapter 10) and `docs/architecture.md` remain true. No deviation from the plan.

### Chromium check
Own script and own builds of both the head SHA and `origin/main`, each published from an exported tree with `-p:IncludeSourceRevisionInInformationalVersion=false`, served with a stubbed API (`/api/account/me`, `/api/sync/changes` with an empty collection) and blocked service workers. Mobile emulation below 768 pixels. Nine routes: `/`, `/series`, `/scan`, `/orders`, `/settings`, `/suggestions`, `/series/new`, `/orders/new`, `/settings/system`.

"Gap" is the smallest distance between two neighboring label texts, "edge" the smallest distance of an outer label to the edge of the screen (negative: beyond it), "entry" the narrowest entry; all in pixels over all routes, from fractional text widths (DOM `Range`). Cut off means that the text is more than 0.05 px wider than its box.

| Font | Width | Language | `origin/main`: cut off; gap; edge | Head: cut off; gap; edge; entry |
|---|---|---|---|---|
| Inter (`system-ui`) | 360 | de | Bestellungen, Einstellungen; -3.7; -6.5 | none; 8.7; 4.3; 58.4 |
| Inter | 360 | en | none; 11.8; 4.3 | none; 25.3; 12.6; 53.8 |
| Inter | 390 | de | Einstellungen; 2.2; -0.5 | none; 14.7; 7.3; 64.4 |
| Inter | 390 | en | none; 17.8; 7.3 | none; 31.3; 15.6; 59.8 |
| Inter | 767 | de | none; 77.5; 37.5 | none; 90.1; 45.0; 139.8 |
| Inter | 767 | en | none; 93.2; 45.0 | none; 106.7; 53.3; 135.2 |
| Roboto (web font) | 360 | de | Einstellungen; 1.0; -0.9 | none; 12.7; 6.3; 58.8 |
| Roboto | 360 | en | none; 15.9; 7.0 | none; 28.3; 14.2; 54.9 |
| Roboto | 390 | de | none; 7.0; 2.6 | none; 18.7; 9.3; 64.8 |
| Roboto | 390 | en | none; 21.9; 10.0 | none; 34.3; 17.2; 60.9 |
| Roboto | 767 | de | none; 82.4; 40.3 | none; 94.1; 47.0; 140.3 |
| Roboto | 767 | en | none; 97.3; 47.7 | none; 109.7; 54.9; 136.3 |

- Phones, head: five entries on every route, together as wide as the screen; every label lies inside the bar vertically; no page is wider than the screen.
- Desktop, 768 and 1280 pixels, German and English, both fonts: six entries, no label cut off, and the boxes of all entries on all nine routes are identical to `origin/main`.
- No page errors. The script ended with `head failures 0`.
- Not measured: San Francisco, which is not available here, and pages filled with data.
- Viewed screenshots of the head: German at 360 (`/orders`, `/settings`), 390 (`/settings`), 768 (`/settings`) and 1280 (`/orders`); English at 360 (`/orders`), 390 (`/series`) and 1280 (`/orders`). All labels are complete and separated. The `origin/main` screenshot in German at 360 shows "Bestellun…" and "Einstellun…".
- Script and screenshots: `/tmp/claude-0/s/410928269256/scratchpad/final/verify.js` and `/tmp/claude-0/s/410928269256/scratchpad/final/shots/`.

## Follow-up candidates
_None_ beyond the one in `01-planner.md`.
