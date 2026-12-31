Role: plan-reviewer
Commit: ed27c37cb50b469e33360d5b28a5d702475a427a
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Tests, 2 (assertion `scrollWidth <= clientWidth`); Approach, table row 390 / de / before | Both properties are rounded to whole pixels, so the assertion misses a label that is cut off by a fraction of a pixel. The row "390, de, before: nothing cut off" is wrong for this reason: the active "Einstellungen" is wider than its box there. The conclusion for the change is unaffected: once a label is cut, the entries have no free space left and the 8 px gap assertion fails. | Text width taken with a DOM `Range` and compared with `getBoundingClientRect().width` of the span, unchanged stylesheet, 390 px, de: "Einstellungen" is cut off, and its text ends 0.5 px beyond the screen. `scrollWidth` reports nothing. With the planned declaration, the same measurement finds no cut label at 360 and 390. | Compare the `Range` width with the box width in the Chromium check, with a tolerance of about 0.05 px, or keep the gap assertion as the decisive one. |
| 2 | note | Notes (fonts of real phones not measured) | Roboto can be measured without installing it in the system or adding it to the repository. | `npm pack @fontsource/roboto` into the scratchpad, served as `@font-face` (weights 400 and 600, `document.fonts` status `loaded`). Smallest gap after the change: de 12.7 px at 360, 18.7 px at 390; en 28.3 and 34.3 px. Nothing cut off. | None needed for the plan. The implementer and the reviewer may reuse the measurement; San Francisco remains unmeasured. |

## Previous findings
_N/A._

## Maintainer questions
_None._

## Checked
- **Coverage:** all four criteria and the scope line about the desktop are mapped. The layout itself is proved by the Chromium check only; the automated test guards the declaration. The plan says so, and `00-lead.md` records the check without a new test dependency. Widths below 360 are stated as out of scope, matching the issue.
- **Premise:** `.app-nav__item` has `flex: 1`, `min-width: 0` and the ellipsis on its `span`; the media query from 48rem sets `flex: none` later with the same specificity. `app-nav` classes are used only by `NavigationMenu.razor`. #12 is closed as completed. #104 has no comments.
- **Layout, own script** (published client, stubbed API, six routes including `/suggestions`, where no phone entry is active): smallest gap between label texts after the change is de 8.7 / 14.7 px and en 25.3 / 31.3 px at 360 / 390, nothing cut off, outer labels at least 4.3 px inside the screen, narrowest entry 53.8 px. Unchanged stylesheet at 360 in German: "Bestellungen" and "Einstellungen" cut off.
- **Other fonts:** Liberation Sans 11.3 px and DejaVu Sans 3.1 px at 360 in German, as the plan states; Roboto see finding 2.
- **Mobile emulation:** at 360 and 390 in both languages the page is as wide as the screen on the five routes, including `/settings` when published without the source revision; the gaps are the same.
- **Desktop:** the boxes of all six entries at 768 and 1280 in both languages are identical with and without the change.
- **Tests:** the anchored pattern `^\.app-nav__item\s*\{` matches exactly one rule, which declares `flex: 1`, so the new test fails before the change. `RepositoryPaths.ClientSourceDirectory` and the `[GeneratedRegex]` pattern in `SharedResourcesTests` exist as described; `MainLayoutTests` covers the links.
- **Concept and conventions:** chapter 10 of `docs/concept.md` and `docs/architecture.md` name only a bottom navigation on phones, which stays true. No text, model, setting or dependency changes.
- **Simplicity:** one declaration; no smaller change keeps wording and font size.
- **Version text:** `.dockerignore` excludes `.git` and the `Dockerfile` passes no revision to `dotnet publish`, so the reasoning for the publish property holds.
- **Scripts and screenshots:** `/tmp/claude-0/s/410928269256/scratchpad/review/` (`check.js`, `mobile.js`, `shots/`); viewed `after-de-360-settings.png`.

## Follow-up candidates
_None_ beyond the one in `01-planner.md`.
