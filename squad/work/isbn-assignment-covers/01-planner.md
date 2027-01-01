Role: planner
Commit: c740879
Verdict: #37: open questions; #123: plan ready

The plan for #37 is complete under the recommended answer to each open question. Where another answer changes the plan, the question says what changes.

## #37

### Goal

A book with an unknown ISBN no longer ends in a dead end. In Receive, the scan is kept as an unresolved scan, and while online the app looks the ISBN up, shows title and cover, and proposes the series, edition and volume. One confirmation assigns the ISBN, creates the volume with its cover if it is not recorded yet, and receives the book. Unresolved scans are listed on `/scan` and on the dashboard and can be resolved or dismissed there later. The page of a volume gets an action that takes its ISBN from a scan.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| An unknown German ISBN is assigned to the correct volume via DNB | `MetadataClient`, `VolumeProposals`, `IsbnAssignment`, `VolumeAssigner` | `IsbnAssignmentApiTests.GermanVolumeIsAssignedViaDnb` (integration, recorded DNB answer); `VolumeProposalsTests`; `ScanPageTests.ProposedVolumeIsAssignedAndReceived` |
| Unresolved scans created offline can be resolved later | Entity, three commands, `UnresolvedScanQueue`, list on `/scan` and dashboard. Until the durable outbox (#39) exists only while the app stays open, see question 1 | `UnresolvedScanQueueTests`; `ScanPageTests.ScanMadeOfflineIsResolvedLater`; `UnresolvedScanApiTests` |
| English only | All code, comments, documents | Review |
| Formatter, warnings, tests | Whole run | Final check |
| Texts in `en` and `de` | Keys below | Existing resource parity test |

Scope items without a criterion of their own: list and dashboard section (`ScanPageTests`, `DashboardPageTests`), dismiss (`UnresolvedScanApiTests`, `ScanPageTests`), "Assign ISBN by scanning" (`VolumeDetailPageTests`).

### Approach

**Shared, `Features/Scan` (new folder)**

- `UnresolvedScanDto : SyncEntityDto` with `Isbn`, `ScannedAt`, `ResolvedVolumeId`. It has no `UserId`: the server sets it and no page shows it, so the client projection could not match the server.
- `CreateUnresolvedScanCommand` (`Isbn`, `ScannedAt`), `ResolveUnresolvedScanCommand` (`VolumeId`), `DismissUnresolvedScanCommand`. Register them on `SyncCommand`. `SyncCommandValidator`: valid non-null ISBN, `ScannedAt` not `default`, `VolumeId` not empty.
- New `SyncCommandError.IsbnMismatch`: the volume does not have the ISBN of the scan.
- `SyncChangesResponse.UnresolvedScans`.

**Server**

- `Features/Scan/UnresolvedScanCommandHandler`, called by `SyncCommandExecutor`, registered in `SyncExtensions`; feed and mapping in `ChangeFeedService` and `SyncDtoMapper`.
  - Create: `UserId` from `IAuditUserProvider`, rejected if there is no such user; `AlreadyExists` for a used ID. Store `ScannedAt.ToUniversalTime()`, because Npgsql rejects a `DateTimeOffset` with an offset for `timestamp with time zone`.
  - Resolve: `Unavailable` for a missing or deleted scan or volume; `IsbnMismatch` if `volume.Isbn != scan.Isbn`; otherwise set `ResolvedVolumeId`. **Why the check:** commands of a request are not atomic together. If the assignment before it is rejected (for example `DuplicateIsbn`), the scan must stay open.
  - Dismiss: soft delete; an already deleted scan is `Applied`, a missing one `NotFound`, like `VolumeCommandHandler.DeleteAsync`.
  - Any signed-in user can resolve and dismiss (question 4).
- No unique index on the ISBN: two devices can record the same book offline, and rejecting the second command would only produce an error nobody can act on. The client groups by ISBN and resolves or dismisses all open scans of it.
- Deleting a volume leaves resolved scans as they are; they are not shown anywhere.

**Client, data layer**

- `CollectionState`, `CollectionStore` (`GetUnresolvedScans()`: not deleted and not resolved; upsert), `CommandProjection` with the same rules as the handler.
- `Features/Metadata/MetadataClient` (new, scoped): `LookupAsync(isbn, cancellationToken)` returns found, unknown (`404`) or failed (everything else, also timeout and unreadable body); `StoreCoverAsync(isbn, id)` returns whether `PUT /api/metadata/covers/{isbn}/{id}` answered `201` or `204`. Follow the error handling of `AniListSearchClient`. Pages may use it, because it changes nothing in the collection.

**Client, `Features/Scan`**

- `UnresolvedScanCommands`: builds the three commands, always for all open scans of an ISBN.
- `UnresolvedScanQueue` (scoped service): records a scan. It does nothing if the ISBN already has an open or unsent scan. It dispatches the create command and keeps the same instance if the server does not answer. It sends kept commands again when `ConnectivityService.Changed` reports a connection and when the user taps "Try again". Never two runs at once.
- `UnresolvedScanOverview`: merges store and queue into one entry per ISBN, newest first, and marks unsent ones. Used by `/scan` and the dashboard.
- `VolumeProposals` (pure, over `CollectionStore` and `IsbnMetadataResponse`):
  - Compare series titles (romaji, English, native) with `SeriesTitle`, or with `Title` if there is none, ignoring case, diacritics, width and punctuation. Ranks: equal; all words of one contained in the other; at least one shared word of four or more letters.
  - The third rank exists because the DNB has German titles and the collection does not: `9783753945811` is "Frieren - nach dem Ende der Reise", the series "Sousou no Frieren". Such a match is only listed first, never preselected, because it is often wrong.
  - Language from the ISBN group: `9783` German; `9780`, `9781`, `9798` English; otherwise unknown. Never preselect an edition in another language than a known one. Among the rest prefer matching publisher (contained either way: `Carlsen Manga!` and `Carlsen`), then a regular over a special edition, then creation.
  - Volume: the one with the looked-up number and no ISBN; "new volume" with this number if the edition has none with it; nothing if the number is unknown or the volume with it has another ISBN.
- `IsbnAssignment.razor` (one instance, keyed by ISBN, below the result region and outside its `role="status"`, so a form is not read out as a status):
  - Looks up when shown and online, with a loading text and cancellation on disposal. Shows cover (`<img src="api/metadata/covers/{isbn}">` if `CoverImageUrl` is set, hidden on `onerror`), title, publisher and release date as far as known.
  - Form: search field (`TitleSearch`), select with the matching editions, select with the volumes of the edition without ISBN plus "New volume", number field for a new volume. Preselected from `VolumeProposals`. A text says if the volume with the looked-up number already has another ISBN. The form stays usable if nothing was found or the lookup failed; then "Try again" is offered.
  - No series or edition is created here. If none fits, a link leads to `/series/new`; the scan stays in the list.
  - If a volume already has the ISBN (assigned elsewhere meanwhile), it shows this volume and only offers to receive it, or to remove the scan from the list if it is already received.
  - Offline it shows `Common.OnlineOnly` and its buttons are disabled.
  - Buttons use `ControlLock`.
- `VolumeAssigner` (scoped service, so an assignment finishes if the user leaves the page):
  1. For a new volume with a cover: `StoreCoverAsync` with a new UUID v7. If this fails, continue without a cover and say so on the result card, because a missing cover must not block a receipt.
  2. Dispatch in one request: `UpdateVolume` or `CreateVolume`; `SetVolumeCover` (base version 1); the unsent `CreateUnresolvedScan` if there is one; `ResolveUnresolvedScan`. An existing volume keeps all other values, also a missing cover, as the maintainer only asked for the cover of created volumes. A new volume gets number, ISBN and, only if the source knows the full day, the release date.
  3. No answer: keep the same instances for "Try again". `DuplicateIsbn`: say so; after the pull the component shows the volume that has the ISBN. Only the volume command decides whether the assignment succeeded.
  4. Success: receive the volume through `ScanSession`. Only after the answer, so a rejected assignment never receives a volume.
- `ScanSession`:
  - `Receive` of an unknown ISBN also records the scan in the queue.
  - `Open(isbn)` shows an unresolved scan as current result, which opens `IsbnAssignment` for it; `Close(isbn)` after a dismissal.
  - `ReceiveAssigned(isbn)` creates the same receipt as a scan, with the existing undo. It replaces `LastResult` only if the mode is Receive and the result is empty or has this ISBN, so it neither hides the next scanned book nor leaves a result behind in Check.
- `UnresolvedScanList.razor`: below the receipts, only in Receive, because Check changes nothing. Entry: ISBN, date of the scan, "Assign", "Dismiss", and for an unsent one the hint and "Try again". The ISBN open in `IsbnAssignment` is left out. "Assign" calls `Open` and moves the focus to the heading of the assignment, which is above the list.
- `ScanPage`: `[SupplyParameterFromQuery] Isbn`. `/scan?isbn=…` switches to Receive and opens this entry if it still exists. New state that moves buttons belongs into `GetControls`.

**Client, dashboard:** third section "Unresolved scans" after the overdue deliveries, entry with ISBN and date, link to `scan?isbn=…`. The empty text also depends on it.

**Client, volume page:** button "Assign ISBN by scanning" opens the new `VolumeDetailEditor.ScanIsbn` with `BarcodeScanner`. After a scan it shows the ISBN, which one it replaces if there is one, and "Save" and "Cancel". An ISBN of another volume, or the one the volume already has, is reported without sending. Saving uses the new `VolumeCommands.AssignIsbn(volume, isbn)`, an `UpdateVolume` with all other values unchanged. The confirmation is there because a wrong book in front of the camera would otherwise overwrite an ISBN. It does not resolve an open scan of this ISBN: that book still has to be received, which its entry then offers.

### Data and migrations

- `UnresolvedScan : EntityBase` with `Isbn` (required, length 13), `ScannedAt`, `UserId` (FK `app_users`), `ResolvedVolumeId` (optional FK `volumes`); `UnresolvedScanConfiguration`; `DbSet`.
- Migration `AddUnresolvedScan` with `CreateChangeSequenceTrigger("unresolved_scans")` and the drop in `Down`. Run `reihitsu-format` over it.
- #123 needs no migration.

### Localization and configuration

No settings. New keys in `en` and `de` (names may be adjusted, both languages together): `Scan.UnresolvedScans`, `Scan.ScannedOn`, `Scan.Assign`, `Scan.Dismiss`, `Scan.NotSent`, `Dashboard.UnresolvedScans`, `VolumeDetail.ScanIsbn`, `VolumeDetail.ReplacesIsbn`, `VolumeDetail.SameIsbn`, and `IsbnAssignment.*` for heading, loading, unknown, failed, search, edition, volume, new volume, number has another ISBN, no matching series, add series, assign and receive, create and receive, receive, remove from the list, cover missing. Buttons in lists need an accessible name with the ISBN.

Change `Scan.UnknownReceiveHint`, which says that nothing was changed and the ISBN has to be entered by hand. New meaning: the scan was added to the unresolved scans.

### Concept and documentation

- `concept.md` 6.1: add unresolved scans to the entities whose writers take the lock first. 6.2: `ResolvedVolumeId` optional, `UserId` is who scanned; dismissing is a soft delete; open means neither.
- 7.1: assigning in Receive also receives the volume; the undo restores the status and keeps the ISBN and a created volume.
- 8.2: the cover is shown with the proposal and stored for created volumes.
- 8.4: every unknown ISBN scanned in Receive is stored as unresolved scan; how the proposal works; the limit before M5.
- 9: feed, command names, and that assigning is online-only.
- 10: rows `/`, `/scan`, `/volumes/{id}`.
- `architecture.md`: "Unknown ISBN: … Nothing is kept or sent" is wrong afterwards; describe queue, assigner and the order assign, then receive. Extend the lists in "Path of a command", "Commands that depend on each other" (`IsbnMismatch`) and "Path of a pull".

### Tests

`Tsundoku.Client.Tests`

- `Features/Scan/VolumeProposalsTests`: each rank; `One piece` 26 from the DNB finds series "One Piece", German edition, volume 26; `Frieren` is listed first but not preselected; a German ISBN never preselects an English edition; publisher and special edition decide; number missing, unknown, or with another ISBN.
- `Features/Scan/UnresolvedScanQueueTests`: no answer keeps the scan; the same `CommandId` is sent again after the connection returns and on retry; no second scan for the same ISBN; no parallel runs.
- `Features/Scan/ScanPageTests`: unknown ISBN is recorded and looked up; `ProposedVolumeIsAssignedAndReceived` (commands, order, receipt with undo); a new volume gets ISBN, full release date and cover; a partial date is left out; a failed cover still creates the volume; rejected assignment neither receives nor resolves; unanswered assignment repeats the same commands; a book scanned during an assignment keeps its result; offline disables assigning and sends no lookup; `ScanMadeOfflineIsResolvedLater`; dismiss; `?isbn=` opens the entry also from Check; Check still sends nothing. `UnknownIsbnShowsHintAndSendsNothing` asserts replaced behavior and is adapted.
- `Features/Metadata/MetadataClientTests`: mapping of every status and failure.
- `Features/Dashboard/DashboardPageTests`: section, link, hidden when empty.
- `Features/Volumes/VolumeDetailPageTests`: scanned ISBN is saved after confirmation with all other values kept; ISBN of another volume is not sent.
- `Features/Sync`: `CollectionServerStub`, `SyncTestData.CreateCommandsOfEveryType`, `CommandProjectionTests`, `SyncCommandValidatorTests`, `SyncCommandSerializationTests`, `CollectionStoreTests`.

`Tsundoku.Server.Tests` (integration, run in CI)

- `Features/Sync/UnresolvedScanApiTests`: create, resolve, dismiss; `ScannedAt` with an offset; `IsbnMismatch` after a rejected assignment leaves the scan open; another user can resolve; unavailable scan and volume.
- `Features/Metadata/IsbnAssignmentApiTests.GermanVolumeIsAssignedViaDnb`: recorded answer of `9783551756367`, lookup with `MetadataClient`, `VolumeProposals`, commands; exactly volume 26 of the German edition gets the ISBN.
- `ClientSynchronizationTests.ProjectionMatchesServerForUnresolvedScans`; `ChangeFeedApiTests`; `CollectionSnapshot`; `SyncCommandFactory`.
- Without Docker: `TsundokuDbContextTests` checks migration and model.

Layout check in Chromium as in `00-lead.md`: `/scan` with a proposal, with a new volume, with list and receipts, and offline; `/` with the new section; `/volumes/{id}` with the scan form. Phone and desktop width, `en` and `de`, no horizontal scrolling with long titles.

### Out of scope

- Keeping unsent scans after a reload (#38, #39).
- Creating a series or edition from the lookup; the issue only names the volume.
- Filling the missing cover or release date of an existing volume.
- Unresolved scans or lookups in Check, which only reads the local store (concept 8.4).

### Open questions

1. **How far does "created offline" go before the outbox exists?** #39 (durable outbox) and #38 (local store) are open. Today a change without an answer is undone, and the app cannot be started offline.
   - a) Keep unsent scans in memory and send them when the connection returns. They survive leaving the page, but are lost if the app is reloaded or closed while offline; the entry says so. #39 makes them durable. Receipts already behave like this.
   - b) Also keep them in the browser storage now. Nothing is lost, but #39 replaces this.
   - c) Move the criterion to M5. Offline, an unknown ISBN is then not recorded until #39.
   - **Recommendation: a.** The criterion is met while the app stays open, and no work is thrown away.
2. **When is an unresolved scan stored while online?** The concept stores one offline and only proposes online.
   - a) Every unknown ISBN scanned in Receive is stored at once and the proposal resolves it. Scanning the next book of a pile loses nothing; a book scanned by mistake has to be dismissed.
   - b) As in the concept. Online, a proposal that is not confirmed is gone with the next scan.
   - c) As b, with a "Save for later" button. Nothing is stored by accident, but every book needs a tap before the next one.
   - **Recommendation: a**, with the change in concept 8.4. With b or c, `Receive` records only offline or on the tap.
3. **Does assigning also mark the volume as received?** The book was scanned in Receive, but the issue only speaks of assigning the ISBN.
   - a) Yes, in one confirmation ("Assign and mark as received"), with the usual undo. The date of receipt is the day of the confirmation, not of the scan.
   - b) Two buttons, with and without receiving.
   - c) No. The book has to be scanned again afterwards, as today.
   - **Recommendation: a.** With c, step 4 of `VolumeAssigner` is dropped.
4. **Who sees an unresolved scan?**
   - a) Everyone, and everyone can resolve or dismiss it, like the rest of the shared collection.
   - b) Only the user who scanned it. Others do not see that a book is still open.
   - **Recommendation: a.** With b, the DTO needs `UserId`, and the server rejects other users.

### Notes

- `#33` and `#35` are closed; the endpoints of #124 are on the branch and need no change.
- The cover endpoints repeat the lookup. If a source failed, the result is not cached, so showing and storing the cover can each take up to 30 seconds. `VolumeAssigner` shows progress meanwhile.
- The server accepts several volumes with the same number, so the form selects a volume and not only a number.

### Revision

_N/A._

### Follow-up candidates

- Offer the cover and release date of the lookup for an existing volume that has none.
- #39 should replace `UnresolvedScanQueue` by the outbox.

## #123

### Goal

With an API key for Google Books, a volume that Google Books and Open Library both have a cover for gets the larger one of Open Library. All other values stay those of the first result.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| With an API key, the larger cover is used if both have one | `MetadataProviderChain` prefers covers of a provider with large covers | `MetadataProviderChainTests.LargerCoverReplacesSmallerOne`, with the DNB and with Google Books as first result |
| A cover only one of them has is still used | The chain keeps the small cover until a large one is found | `MetadataProviderChainTests.OnlyCoverIsKept` for each source |
| Other fields and their source do not change | Only `CoverImageUrl` is taken over | Both tests compare the whole `IsbnMetadataResponse` |
| English only, formatter, warnings, tests | Whole run | Final check |

### Approach

**Decision: fixed preference for Open Library.** Measured while planning, comparing the `-L` cover of Open Library with the Google Books cover at `zoom=1`:

- 30 ISBNs of VIZ, Yen Press and Carlsen. Both sources had a cover for 26 of them, and the one of Open Library was larger in width and height every time: its smallest had 196x293 pixels, most had a height of 400 to 500, and one was 500x281. All covers of Google Books were 128 pixels wide and 144 to 202 high.
- The Google covers were requested by ISBN at `books.google.com`, not through the API, for which there was no key.
- The three ISBNs without a cover at Open Library have `"covers": null`, which `OpenLibraryMetadataProvider` already reads as no cover.

Rejected: comparing the real sizes needs two downloads per lookup and a parser for image dimensions. A larger image of Google Books needs another request per book and depends on the key.

- `IMetadataProvider.HasLargeCovers`: `true` only for Open Library. An explicit property instead of relying on Open Library being last, so a new provider does not change the rule by accident.
- `MetadataProviderChain.FindAsync`:
  - The first result determines all values, as before.
  - A later cover is taken over if there is none yet or if the provider has large covers.
  - The chain ends early only when it has a large cover. A result of Google Books with a cover therefore also asks Open Library.
  - With a large cover, only failures before the first result count, as before. Otherwise every failure counts, so a small cover is not cached for 30 days because Open Library was unavailable. The result is returned either way.

### Data and migrations

_None._

### Localization and configuration

_None._

### Concept and documentation

- `concept.md` 8.2: rule for covers in the introduction of the providers and, in the last paragraph, when a result is not cached.
- `architecture.md`, "Metadata": the introduction, "Failures", "No retries" (Google Books results now also ask Open Library), and the caching paragraph.
- Comments that describe the old rule: summary and remarks of `MetadataProviderChain`, `MetadataLookupResult.HasFailures`, `MetadataLookupService.FindAsync`.

### Tests

`MetadataProviderChainTests` (`Tsundoku.Server.Tests`, no Docker). First the reproduction: `LargerCoverReplacesSmallerOne` fails on the current code.

- `LargerCoverReplacesSmallerOne` and `OnlyCoverIsKept`, see above.
- `FailureOfLargerSourceKeepsSmallerCover`: Open Library answers `503`; the cover of Google Books stays and `HasFailures` is `true`.
- `LaterProvidersAreNotAsked` asserts the replaced behavior and becomes one of the tests above. The Google Books case of `MissingCoverIsTakenFromLaterProvider` also stubs a cover at Open Library, so its expectation changes.
- `MetadataLookupServiceTests` (integration): a small cover after a failure of Open Library is not cached.

### Out of scope

- Replacing covers that are already stored for volumes.

### Open questions

_None._

### Notes

- Cached results keep the smaller cover for up to 30 days, as after #124.
- A lookup that Google Books answers first now waits for Open Library, at most 10 seconds longer. The limit of 30 seconds stays.
- Open Library reset many connections during the measurement. Such a lookup returns the small cover and is repeated next time.

### Revision

_N/A._

### Follow-up candidates

_None._

## Whole run

- Order: #123 first, because it is small and #37 shows its covers; then #37 from the data layer to the pages.
- Docker is not available here (`docker info` fails), so the integration tests run in CI only.
- No file was changed except this handover.
