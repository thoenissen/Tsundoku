Role: implementer
Commit: 09ada392b324f4fbbef4788adf3ca51e78779c6f
Verdict: done

## #32

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/wwwroot/css/app.css` | `.volume-readers__current` takes a whole line; in a grid with readers the content of the tiles starts at the top | Grid shows the read state per user |

### Deviations from the plan
_None._

### Tests
No test was added or changed: both findings are only visible in a browser, and the markup is unchanged. They were reproduced with the measuring script below against the client of the reviewed commit.

### Repairs
- **#1: fixed.** Every user who is currently reading has a line of their own (`flex: 0 0 100%`) at every tile width, below the readers. This also separates two users who are both currently reading.
- **#2: fixed.** `.volume-grid:has(.volume-readers) .volume-tile` aligns the content to the top. A grid without any reader keeps the centered content; so does the volume picker of the orders, which shows no readers.

### Follow-up candidates
- German, page width 320 px: the labels of the bottom navigation touch each other ("ÜbersichtSammlungScannen..."). Seen on `/series/{id}`; this run does not change the navigation.

## #111
No change in this round.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --force -- src/Tsundoku.Client/wwwroot/css/app.css`: `No .cs files found.`; `--check`: `0 of 538 file(s) need formatting.`, exit code 0
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --filter "Category!=Integration"`: client `Failed: 0, Passed: 1041`; server `Failed: 0, Passed: 350`
- Integration tests did not run: Docker is not available. They were not repeated against a private cluster, because only a style sheet changed.

### Layout check in Chromium
- **Repeat:** `cd /tmp/claude-0/s/906247907979/scratchpad/repair1 && node run.js new [state]`; `old` instead of `new` uses the client the reviewer published. The client was published again into `repair1/new/app`. Screenshots: `new/shots/<state>_<width>_<de|en>.png` (page) and `..._grid.png` (grid).
- **States of `/series/{id}`:** no reader, one reader, one current reader, several (up to five readers, up to two current), many (up to nine users on a tile), many current (nine), each of the last three also selected; several also dark and dark selected. German and English at 320, 345, 360, 390, 415, 465, 485, 768, 810, 830, 890, 905 and 1280 px: 572 screenshots.
- **Measured** there and in 5 px steps from 320 to 1600 px (257 widths): a current reader on one line with another avatar, numbers of a row at different heights, content outside its tile, horizontal overflow, console errors.
  - New client, all ten states with readers: 0 affected widths, no errors.
  - Old client, state "several": all 257 widths affected, at 390 px by both findings (2 tiles, numbers 14.3 px apart).
  - No reader: the script reports 28 problems, all in this state. Numbers next to a tile with a two-line label are 8.8 px apart, as before this repair: the page screenshots of old and new client at 320, 390 and 1280 px in both languages are identical byte for byte.
- **Viewed:** contact sheets of the grid in all eleven states at 320, 390 and 1280 px (German) and 360 and 768 px (English); "several" (German) and "many current" (English) at the other eight widths; whole pages in both languages for "several" at 320, 360, 390, 768 and 1280 px, plus selected at 390 px. The other files were only measured.
- **Seen:** the book is always directly left of its own avatar and on a line of its own, statuses and numbers of a row are level, nothing is cut off, and icons and avatars are recognizable on selected tiles and in dark. Tiles get taller with each current reader: nine of them make a tile about 260 px tall, and the other tiles of the row are empty below their content.
