Role: reviewer
Commit: 9d81a86200537534b2d92b8c8bfd24191699a5a1
Verdict: #32: pass; #111: pass

## #32

### Scope
Head `9d81a86200537534b2d92b8c8bfd24191699a5a1`, base `4bcbae9e1d006e38150bf8c4ba3cc1a686f19bcc` (`origin/main`); repair delta against `c37027c81db4ff8cab98f5d8b3ab95394692a38f`. The checkout is the head SHA. Outside `squad/work/` the delta changes only `src/Tsundoku.Client/wwwroot/css/app.css` (9 lines added, 1 removed), as `06-implementer.md` describes. The repair did not grow beyond findings 1 and 2. The rest of the change was reviewed in full in `05-reviewer.md` and was not reviewed line by line again.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 3 | note | `src/Tsundoku.Client/wwwroot/css/app.css`, comment above `.volume-grid:has(.volume-readers) .volume-tile` | The comment says that the readers make the tiles of a row differently tall. The tiles of a row are stretched to the same height; it is their content that differs in height. | Say "The readers make the content of the tiles of a row differently tall" |

### Previous findings
- `#1`: closed. Every current reader has a line of their own below the readers at every measured width, with the book directly left of its own avatar.
- `#2`: closed. The status icons and the numbers of a row are level in every grid with readers.

### Checked
- **Reach of the style rules:** `.volume-tile` is also used by the volume picker of the orders. It shows no readers, and its tiles keep the centered content (six tiles in the browser, no `.volume-readers`, `justify-content: center`).
- **Grid without any reader:** keeps the centered content, so numbers next to a tile with a two-line label are 8.8 px apart. `06-implementer.md` reports this; it is not caused by the readers and is not a finding.
- **Concept:** section 10 ("set apart from them a book icon with the avatar") now agrees with the page.
- **Tests:** no test was changed. The missing test is acceptable: the markup is unchanged, and the test projects cannot measure a layout.

### Checks run
See `Whole run`.

### Follow-up candidates
Existing defects outside this run, all seen again in this check:
- German, page width 768 px, `.volume-status-buttons`: "Wunschliste" sticks out of its button by 5.2 px on both sides, "Nicht vorhanden" is 0.2 px from the border (measured on `/volumes/{id}`).
- German, page width 320 px: the labels of the bottom navigation touch each other, on every page.
- `.action-bar` touches the buttons above it on `/volumes/{id}` (`05-reviewer.md`); not checked again.

## #111

### Scope
As for #32. The repair changes nothing for this issue.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| _None._ | | | | |

### Previous findings
_N/A._ The previous review had none.

### Checks run
See `Whole run`.

### Follow-up candidates
_None._

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 538 file(s) need formatting.`, exit code 0
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client `Failed: 0, Passed: 1041`; server `Failed: 0, Passed: 350`
- Integration tests did not run: Docker is not available. They were not repeated against a private cluster, because only a style sheet changed since `05-reviewer.md`. CI runs them.

### Layout check in Chromium
- **Setup:** client published from an export of the head SHA to `/tmp/claude-0/s/906247907979/scratchpad/review2/app`. The stubbed API is the one of the earlier checks; states, measurements and screenshots are new. Scripts in `review2/layout`: `my.js`, `my2.js`, `myold.js`, `probe.js`; screenshots in `shots`.
- **Measured on `/series/{id}`:** another avatar on the line of a current reader, order, distance and centering of book and avatar, icons and numbers of a row at different heights, content outside its tile, horizontal overflow, console errors.
  - Up to two current readers on a tile: every width from 320 to 1600 px, German and English: 0 affected widths.
  - Up to nine users on a tile, nine current readers, one current reader, and each state also dark with selected tiles: 7 px steps over the same range: 0 affected widths.
  - No reader: only the 8.8 px described above, at every measured width.
  - Font size of 200 % at 390 and 1280 px: no problem.
  - Counter-check: the same script reports the client of the previously reviewed commit at all 1281 widths. So the measurement detects both findings.
- **Correction during the check:** in the first run the stub ignored the reading progress of the states "nine current readers" and "no reader". Their results were discarded, and both were repeated with `my2.js`; the results above are those of the repetition.
- **Viewed `/series/{id}`:** the grid at 320, 345, 390, 415, 768, 810, 830, 890, 1280 and 1440 px in German and at 460, 485, 905, 1280 and 1440 px in English; whole pages at 390 and 1280 px in both languages and at 768 px in German; many readers, nine current readers, one current reader, no reader, a series read again, dark and selected at 390 px. The other screenshots were only measured. The groups are clearly apart, nothing is cut off. Nine current readers make a tall tile with empty space in the other tiles of the row, as `06-implementer.md` says.
- **Viewed `/volumes/{id}`:** 320, 390, 768 and 1280 px in both languages, and with an override at 390 and 1280 px in German. No defect of this change. The tightest place is "Ungelesen" at 320 px: 3.5 px to the edge of its button on both sides, inside the button.
- **Viewed `/settings`:** 320 and 390 px in both languages; after a success at 390 px in both languages; after `429` at 320, 390 and 768 px in German and at 1280 px in both languages. No defect. After an answer the buttons stay locked for a moment and are enabled again, as the double-tap lock intends.
- No horizontal overflow, no unexpected console error, no request without a stub on any of these pages.
