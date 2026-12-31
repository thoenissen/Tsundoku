Role: implementer
Commit: c3b0201ddc9c866369bb0283489775b6c584ee6c
Verdict: done

## #32

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Progress/` (`ReadState`, `ReadStateResolver`, `VolumeReadOverrideDto`, `SetVolumeReadOverrideCommand`), `Features/Account/UserDto.cs` | New: rules of 7.2 in the changed version, contract of the override and of the users in the feed | Different read states; precedence of overrides |
| `src/Tsundoku.Shared/Features/Sync/` | Feed carries `Users` and `VolumeReadOverrides`; command registered and validated | Different read states |
| `src/Tsundoku.Data/` | Entity, configuration, `DbSet`, migration `AddVolumeReadOverride` with the trigger | Precedence of overrides |
| `src/Tsundoku.Server/Features/Progress/VolumeReadOverrideCommandHandler.cs`, `VolumeReadOverrideUpdater.cs` | Handler steps 1 to 5 of the plan; deletion of overrides with their volumes | Precedence of overrides |
| `src/Tsundoku.Server/Features/Sync/`, `Series/*CommandHandler.cs`, `Volumes/VolumeCommandHandler.cs` | Feed, mapping, dispatch, registration, call of the updater | Both |
| `src/Tsundoku.Client/Features/Sync/` (`CollectionState`, `CollectionStore`, `CommandProjection`) | Users and overrides in the store, projection of the command and of deletions | Both |
| `src/Tsundoku.Client/Features/Progress/` (`VolumeReadState`, `VolumeReadStates`, `UserAvatar`, `VolumeReaders`, `VolumeReadStateSection`) | New display components | Grid and volume page |
| `src/Tsundoku.Client/Features/Volumes/` (`VolumeTile`, `VolumeDetailPage`, `VolumeCommands`), `Features/Series/` (`EditionSection`, `SeriesDetailPage`), `Components/Icon*`, `wwwroot/css/app.css` | Avatars and book icon on the tile, card on the volume page | Grid and volume page |
| `src/Tsundoku.Client/Features/AniList/AniListLinkClient.cs` | Pull after unlinking | Different read states |
| `SharedResources.resx`, `SharedResources.de.resx` | Nine `ReadState.*` keys | Texts in `en` and `de` |
| `docs/concept.md` (6.1, 6.2, 7.2, 9, 10), `docs/architecture.md` | As planned | Documentation |

Notes of the plan review: 1: the concept names the case in which the display name is the subject; no code comment claims the opposite. 2: `CollectionSnapshot` contains the overrides. 4: the number of users is part of `GetControls()`, covered by `VolumeDetailPageTests.NewUserLocksButtons`. 5: `docs/architecture.md` mentions the check of the user and `Features/Progress`. 3 stays as planned.

### Deviations from the plan
- The row of avatars is a component of its own (`Features/Progress/VolumeReaders`), because `VolumeTile` has two branches (link and button) that would repeat it.
- `ChangeFeedApiTests.UsersAndCoverImagesAreNotReturned` is now called `CoverImagesAndOtherValuesOfUsersAreNotReturned`. `CursorIsKeptWithoutChanges` lost its assertion of cursor 0; the new `UsersMoveCursor` covers the initial cursor.

### Tests
All tests named in the plan exist, partly under other names. New classes: `ReadStateResolverTests`, `VolumeReadStatesTests`, `VolumeReadOverrideApiTests` (integration). Extended: `CommandProjectionTests`, `CollectionStoreTests`, `SyncCommandValidatorTests`, `SyncCommandSerializationTests`, `VolumeTileTests`, `SeriesDetailPageTests`, `VolumeDetailPageTests`, `AniListLinkClientTests`, `SharedResourcesTests`, `TsundokuDbContextTests`, `SyncCommandExecutorTests`; integration: `ChangeFeedApiTests`, `ClientSynchronizationTests`, `SyncCommandApiTests`, `ReadingProgressApiTests`. No bug, so no reproduction. The tests were written together with the code, not run against the old code.

### Repairs
_N/A._

### Follow-up candidates
- `/volumes/{id}` and probably `/series/{id}`: the bar with a problem text (`.action-bar`) touches the last buttons of the page without a gap when the page is scrolled to its end (`volume_rejected_*` in the layout check). The bar follows the `fieldset` directly and has no top margin in `app.css`. Neither was changed in this run.

## #111

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Progress/` (`ReadingProgressClient`, `ProgressSyncResult`, `ProgressSyncStatus`), `Program.cs` | New: request, interpretation of the answer, pull after a success | Start a sync; message per failure |
| `src/Tsundoku.Client/Features/Settings/AniListLinkSection.razor(.cs)` | Button, text while it runs, messages, reload of the link after `409` | Both |
| `SharedResources.resx`, `SharedResources.de.resx` | Nine `AniListLink.Sync*` keys | Texts in `en` and `de` |
| `docs/concept.md` (8.1, 9, 10), `docs/architecture.md`, `docs/anilist.md` | As planned | Documentation |

### Deviations from the plan
- The plan leaves position and style of the button open: it is the last one in the row and has the primary style.
- `GetControls()` additionally contains whether the link is usable, because that decides whether the button is shown.

### Tests
New: `ReadingProgressClientTests`. `AniListLinkSectionTests` has the tests named in the plan plus `FailedPullAfterSyncIsReported`; the six existing tests named there expect the new button, and `LinkedAccountWithoutApiClientCanOnlyBeUnlinked` is now `LinkedAccountWithoutApiClientCannotBeLinkedAgain`. `SharedResourcesTests.EveryProgressSyncStatusHasText` is new.

### Repairs
_N/A._

### Follow-up candidates
_None._

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 538 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --filter "Category!=Integration"`: client `Failed: 0, Passed: 1041`; server `Failed: 0, Passed: 350`
- Integration tests: Docker is not available, so they did not run in the repository as they are. The sandbox has PostgreSQL 16 binaries, so they ran in a copy of the tree whose `PostgreSqlFixture` pointed at a private cluster: `Failed: 10, Passed: 271`. The 10 failures are `ContainerImageTests` (9) and `PostgreSqlContainerTests` (1), which test the containers themselves; every other integration test passed, including all new ones. The project uses PostgreSQL 19, so CI remains the authoritative run. Repeat with `pg.sh`, `integration.sh "Category=Integration"` and `pg.sh stop` in `/tmp/claude-0/s/906247907979/scratchpad`. The cluster was stopped and removed.

### Layout check in Chromium
- How: published client of the commit above, served by a Node server with a stubbed API and the Content Security Policy of the server; Playwright; 360 x 800 and 1280 x 900; German and English. 23 states, 92 screenshots, all of them viewed (as contact sheets).
- Repeat: `cd /tmp/claude-0/s/906247907979/scratchpad/layout && node check.js [name filter]` (about 5 minutes). Screenshots: `/tmp/claude-0/s/906247907979/scratchpad/layout/shots/<state>_<phone|desktop>_<de|en>.png`. `node sheet.js <out.png> <width> <name> ...` puts several next to each other. After a code change, first run `dotnet publish -c Release src/Tsundoku.Client -o /tmp/claude-0/s/906247907979/scratchpad/layout/app`.
- The script also measures horizontal overflow, clipped texts, avatars outside of their tile, and console errors including violations of the policy. Result: `problems: 0 unstubbed: []`.
- `/series/{id}` (light, dark, selected, 12 users, a series read again): tiles without readers keep their look, except that they are as tall as the tallest tile of their row. Two avatars fit next to each other at the narrowest width, and further ones wrap. Readers come first, then the book icon with the avatar. Avatars and icons are recognizable on selected tiles in both themes. With nine readers a tile gets about three times as tall, and nothing is cut off.
- `/volumes/{id}` (light, dark, override set, override rejected): the long name wraps, on the phone in up to six lines next to "Wird gerade gelesen"; the three buttons fit, and "From AniList" wraps to two lines on the phone.
- `/settings` (linked, without API client, expired, dark, running, and every message; both outcomes of `409`): on the phone the three German buttons are below each other, in English the sync button is in a second row; on the desktop all are in one row. The section is disabled while the sync runs.
- Nothing had to be corrected in the client. Not covered by screenshots: offline, and a real touch device.
