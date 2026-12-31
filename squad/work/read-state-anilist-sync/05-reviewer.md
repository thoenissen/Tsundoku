Role: reviewer
Commit: c37027c81db4ff8cab98f5d8b3ab95394692a38f
Verdict: #32: findings; #111: pass

## #32

### Scope
Head `c37027c81db4ff8cab98f5d8b3ab95394692a38f`, base `4bcbae9e1d006e38150bf8c4ba3cc1a686f19bcc` (`origin/main`); full review. The checkout is the head SHA, and the diff is what `04-implementer.md` describes.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `src/Tsundoku.Client/wwwroot/css/app.css`, `.volume-readers` and `.volume-readers__current` (markup in `VolumeReaders.razor`) | Users who are currently reading are not set apart from the readers when both fit into one line of a tile, so the tile does not show whose state the book icon marks. The gap between a reader and the book icon is 2 px, and so is the gap between the icon and the avatar it belongs to. At 390 px (a common phone width), volume 3 (Alice, Bob, Maximiliana have read it, Émile is reading it) ends with the line `[Maximiliana] [book] [Émile]`, and volume 5 shows `[B] [book] [Alice]`. Maintainer answer 2 in `00-lead.md`, the plan and concept 10 ask for the marker to be set apart. Measured in 5 px steps from 320 to 1600 px: it happens with tiles about 72 to 88 px wide, among others at page widths of 320 to 345, 380 to 415, 460 to 485, 810 to 830 and 890 to 905 px. The check of the implementer used 360 and 1280 px, where the tiles are narrower and the icon wraps to a line of its own. | Separate the two groups at every tile width, for example with a line of their own for the current readers, or with a clearly larger gap before the first one. Repeat the layout check also at 390 px |
| 2 | note | `src/Tsundoku.Client/wwwroot/css/app.css`, `.volume-tile` (`justify-content: center`) with `.volume-readers` | The status icons and numbers of one row are at different heights as soon as the tiles have a different number of reader lines, because the content of the stretched tiles is centered. With 12 users, the numbers in a row of the desktop grid differ by about 70 px. Nothing is cut off. | Align the content to the top if tiles in a row have readers |

### Previous findings
_N/A._

### Checked
- **Criteria:** the rules of `ReadStateResolver` match maintainer answer 4 and concept 7.2, with a test per rule and boundary. Different read states and the precedence of overrides are proved by unit, component and integration tests.
- **Server:** the user of the command is compared with the signed-in one before anything is read; the handler runs under the lock of the executor; an existing override is found by user and volume, so the filtered unique index cannot be violated; deleting a volume, edition or series removes the overrides. The trigger of `app_users` takes the lock itself, so writers of users that do not take it first cannot make a cursor skip a user. `UserDto` contains no subject, token or AniList data.
- **Client:** the projection has the same rules and versions as the handler (`ProjectionMatchesServerForReadOverrides`). `AccountService` returns a cached result, so `OnInitializedAsync` does not delay `OnParametersSet`.
- **Migration:** trigger in `Up` and `Down`, snapshot matches the model.
- **Deviations:** both are listed and justified. `CursorIsKeptWithoutChanges` was not weakened: its former initial assertion contradicts the approved contract, and `UsersMoveCursor` covers the initial cursor.
- **Tests:** no existing test was skipped or deleted. No test covers finding 1, which is only visible in a browser.

### Checks run
See `Whole run`.

### Follow-up candidates
- `/volumes/{id}` and `/series/{id}`, German, at a page width of 768 px: "Wunschliste" sticks out of its button in the four-column group of status buttons, on both sides, and "Nicht vorhanden" touches the border. `.volume-status-buttons` switches to four columns at 48rem, where the side navigation leaves only about 430 px. Exists on `origin/main`; not changed by this run.
- Confirmed from `04-implementer.md`: `.action-bar` touches the buttons above it without a gap when `/volumes/{id}` with a problem text is scrolled to its end, at 320, 390 and 1440 px. Exists on `origin/main`. `/series/{id}` was not affected in the selection mode, where the bar follows a card.

## #111

### Scope
As for #32.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| _None._ | | | | |

### Previous findings
_N/A._

### Checked
- **Criteria:** the button starts `POST /api/anilist/sync` and pulls after `204`. `SyncService` runs its calls in order, so the pull always starts after the answer and cannot be merged with an earlier one. `409`, `429`, `503`, `502`, every other status, a missing answer, a timeout and a failed pull each have a message and a test.
- **Endpoint:** `ReadingProgressEndpoints` answers `204`, `409`, `429` and `401`, and `502` or `503` through `CreateFailureResponse`; `Retry-After` is sent in seconds, as the client expects.
- **State:** the button is only shown for a usable link; the section is locked during the sync; after `409` the link is loaded again; a page that was left still loads the progress.
- **Deviations:** both are listed and justified.
- **Concept:** 8.1, 9 and 10 as well as `docs/architecture.md` and `docs/anilist.md` agree with the code.

### Checks run
See `Whole run`.

### Follow-up candidates
_None._

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 538 file(s) need formatting.`, exit code 0
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --filter "Category!=Integration"`: client `Failed: 0, Passed: 1041`; server `Failed: 0, Passed: 350`
- Integration tests: Docker is not available, so they did not run as they are. In a copy of the head SHA whose fixture points at a private PostgreSQL 16 cluster: `Failed: 10, Passed: 271, Total: 281`. The 10 failures are `ContainerImageTests` (9) and `PostgreSqlContainerTests` (1), which cannot connect to Docker. The project uses PostgreSQL 19, so CI remains the authoritative run. The cluster was stopped and removed.

### Layout check in Chromium
- **Setup:** client published from an export of the head SHA into `/tmp/claude-0/s/906247907979/scratchpad/review/app`. The script of the implementer was checked before it was used: paths, status codes, property names and `Retry-After` of the stubbed API match the endpoints and DTOs, the Content Security Policy is the one of `SecurityHeadersMiddleware`, and no request was left without a stub.
- **States of the implementer:** 23 states at 360 and 1280 px in German and English, 92 new screenshots: `problems: 0 unstubbed: []`.
- **Added states** (`extra.js`, screenshots in `shots2`): real window heights including the end of the page, order history, 12 users, offline, confirmation of unlinking, dark error, each at 320, 390, 768 and 1440 px in German and English. Selecting tiles by a simulated tap failed at 320 x 568 px, because the selection bar covers the tile; the page can be scrolled so that it is reachable.
- **Viewed:** contact sheets with every state in at least one language and width, and an enlarged screenshot of the grid at 390 px. Not every single file was viewed.
- **`/series/{id}`:** findings 1 and 2; otherwise nothing is cut off, and avatars and icons are recognizable in both themes and on selected tiles.
- **`/volumes/{id}`:** no defect of this change. A very long name wraps, at 320 px also within a word.
- **`/settings`:** no defect. The buttons wrap on phones, and every message, the running sync, offline and the confirmation fit.
- **Repeat finding 1:** `cd /tmp/claude-0/s/906247907979/scratchpad/review/layout && node zoom.js` writes `zoom390.png` and prints the affected widths as `[page width, tile width, [gap before the icon, gap after it], number of tiles]`.
