Role: implementer
Commit: b3320ce
Verdict: done

## #37

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Scan/*`, `Features/Sync/*` | `UnresolvedScanDto`, three commands, validation, `IsbnMismatch`, feed | Resolved later |
| `src/Tsundoku.Data` (`UnresolvedScan`, configuration, migration `AddUnresolvedScan`) | Table with change sequence trigger | Resolved later |
| `src/Tsundoku.Server/Features/Scan/UnresolvedScanCommandHandler.cs`, `Features/Sync/*` | Create, resolve, dismiss; feed and mapping | Resolved later |
| `src/Tsundoku.Client/Features/Sync/*` | State, store query, projection | Resolved later |
| `src/Tsundoku.Client/Features/Metadata/*` | `MetadataClient`: lookup and storing the cover | Assigned via DNB |
| `src/Tsundoku.Client/Features/Scan/VolumeProposals.cs`, `IsbnAssignment.razor(.cs)`, `VolumeAssigner.cs` | Proposal, form, assign then receive | Assigned via DNB |
| `src/Tsundoku.Client/Features/Scan/UnresolvedScan*.cs`, `UnresolvedScanList.razor`, `UnresolvedScanStatus.razor` | Queue, overview per ISBN, list, one state text for all places | Resolved later |
| `ScanSession`, `ScanPage`, `ReceiveResult`, `ReceiveResultCard` | Recording, resolving, `ReceiveAssigned`, `?isbn=` | Both |
| `Features/Dashboard/DashboardPage.razor(.cs)` | Third section | Scope: dashboard |
| `Features/Volumes/ScanIsbnForm.razor(.cs)`, `VolumeDetailPage`, `VolumeCommands.AssignIsbn` | "Assign ISBN by scanning" | Scope: volume page |
| `SharedResources.resx`, `SharedResources.de.resx`, `app.css` | Texts and styles | Texts in `en` and `de` |
| `docs/concept.md`, `docs/architecture.md` | The sections the plan lists | Documentation |

Notes 13 to 17 of `05-plan-reviewer.md`:
- 13: a scan during a running assignment only shows its state (`RescanDuringAssignmentChangesNothing`).
- 14: running, rejected and failed dismissal have a text; the card follows the view (`DuplicateIsbnShowsOwner`).
- 15: an edition is not preselected if both publishers are known and differ (`EditionOfOtherPublisherIsNotPreselected`).
- 16: number of shared words, then title (`SimilarTitlesAreOrderedBySharedWords`).
- 17: the loss after an expired session is in concept 8.4. The entry itself only names reloading and closing while offline.

### Deviations from the plan
- The page tests named `ScanPageTests` in the plan are in a class of their own, `ScanPageAssignmentTests`. `UnknownIsbnShowsHintAndSendsNothing` was replaced there by `UnknownIsbnIsRecordedAndLookedUp`.
- Offline before any lookup, `IsbnAssignment` shows `Common.OnlineOnly` instead of the form. If the connection is lost after the lookup, the form stays with the text and a disabled button.
- While the lookup runs, only the loading text and the actions of the scan are shown; the form follows with the result or the failure.
- The entries of the edition list start with the type ("Manga: ONE PIECE – Carlsen"), because a phone cuts off the end.
- Additional keys: `Scan.Isbn`, `Scan.KnownIsbn`, `Scan.Assigning`, `VolumeDetail.ScannedIsbn`, `IsbnAssignment.ChooseVolume`, `.LookUpAgain`, `.ReleaseDate`.

### Tests
- New: `ScanPageAssignmentTests`, `UnresolvedScanQueueTests`, `VolumeProposalsTests`, `MetadataClientTests`, `UnresolvedScanApiTests`, `IsbnAssignmentApiTests`.
- Extended: `DashboardPageTests`, `VolumeDetailPageTests`, `VolumeCommandsTests`, `CollectionStoreTests`, `CommandProjectionTests`, `SyncCommandValidatorTests`, `ClientSynchronizationTests`, `ChangeFeedApiTests`, `SyncCommandApiTests`, and the shared test data and stubs.
- The page tests found a defect during the work: `IsbnAssignment` was not rendered again when only the store or the queue changed. It now observes both.

### Repairs
_N/A._

### Follow-up candidates
_None_ beyond those in `00-lead.md`.

## #123

### Changes
| File | What changed | Criterion |
|---|---|---|
| `MetadataProviderChain.cs`, `IMetadataProvider.HasLargeCovers` and its three implementations | The cover of Open Library is preferred; a small one is kept until then | All three |
| `MetadataLookupResult.cs`, `MetadataLookupService.cs` | Comments | |
| `docs/concept.md` 8.2, `docs/architecture.md` | Rule for covers and caching | |

### Deviations from the plan
- `MissingCoverIsTakenFromLaterProvider` was merged into the new tests instead of adapted: its case Open Library is `OnlyCoverIsKept`, its case Google Books with a cover at Open Library is `LargerCoverReplacesSmallerOne`.

### Tests
- `LargerCoverReplacesSmallerOne` (DNB and Google Books first), `OnlyCoverIsKept`, `FailureOfLargerSourceKeepsSmallerCover`, `SmallCoverAfterFailureIsNotCached` (integration); `ProviderWithoutResultIsSkipped` adapted.
- Before the fix, `LargerCoverReplacesSmallerOne` failed in both cases: the address was the one of `books.google.com` instead of `covers.openlibrary.org`. `FailureOfLargerSourceKeepsSmallerCover` and the adapted test failed as well.

### Repairs
_N/A._

### Follow-up candidates
_None_ beyond the one in `00-lead.md`.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 640 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"`: server 493 passed, client 1276 passed.
- Integration tests: Docker is not available. They ran outside the repository in a copy of the tree whose `PostgreSqlFixture` was changed to a local PostgreSQL 16 instead of the container `postgres:19`: 306 passed. An earlier run with a limit of 300 connections had failures with "too many clients", because all classes share that one server; with 1000 there were none.
- Not run: `ContainerImageTests`, `PostgreSqlContainerTests`, and anything against `postgres:19`. CI runs them.

### Layout check
Published client in the pre-installed Chromium against a stubbed API, with the Content Security Policy of the server. Every state at 360x740 and 1280x800, in German and English, light theme. The run reports horizontal overflow and console errors; the last run reported none. All screenshots were taken automatically; a selection of them was looked at, covering every state at least once, mostly at phone width.

- `/scan`: proposal, received, new volume, cover missing, volume already received, two series with the same title, volume with another ISBN, long titles, list with receipts, offline after one and after two scans, scan rejected, lookup running, unknown and failed, assignment running, unconfirmed and rejected, volume that already has the ISBN (ordered and received, opened with `?isbn=`), failed dismissal, search.
- `/`: three stored scans; an unsent scan together with a release.
- `/volumes/{id}`: button, scanner before and after a scan, ISBN of another volume, own ISBN, saved.

Found and fixed: the volume list was cut off at half width; the type in the edition list could be cut off behind a long title; the search was between edition and volume; a running assignment showed an additional "Loading…"; a divider without content above it.
Also checked: the browser keeps the selected edition while the search changes the list, and the heading that gets the focus is not hidden by the app bar.

Scripts: `check.js`, `server.js` and `sheet.js` in `/tmp/claude-0/s/605710742793/scratchpad/layout`; screenshots in `shots` there. `node check.js [state,...]` needs the client published to `site` there.

### Not verified
- A real camera, the decoder and a real device; the scanner module was stubbed.
- The real metadata sources; the lookup uses recorded and stubbed answers.
- The dark theme.

The prompt contained no intended solution or suspected cause.
