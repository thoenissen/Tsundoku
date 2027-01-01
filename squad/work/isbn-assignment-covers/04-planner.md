Role: planner
Commit: b5e2230
Verdict: plan ready

First revision after `03-plan-reviewer.md`, with the maintainer's answers from `00-lead.md`. This file holds the whole plan and replaces `02-planner.md`.

## #37

### Goal

A book with an unknown ISBN no longer ends in a dead end. In Receive, the scan is kept as an unresolved scan, and while online the app looks the ISBN up, shows title and cover, and proposes the series, edition and volume. One confirmation assigns the ISBN, creates the volume with its cover if it is not recorded yet, and receives the book. Unresolved scans are listed on `/scan` and on the dashboard and can be resolved or dismissed, directly after the scan or later. The page of a volume gets an action that takes its ISBN from a scan.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| An unknown German ISBN is assigned to the correct volume via DNB | `MetadataClient`, `VolumeProposals`, `IsbnAssignment`, `VolumeAssigner` | `IsbnAssignmentApiTests.GermanVolumeIsAssignedViaDnb` (integration, recorded DNB answer); `VolumeProposalsTests`; `ScanPageTests.ProposedVolumeIsAssignedAndReceived` |
| Unresolved scans created offline can be resolved later | Entity, three commands, `UnresolvedScanQueue`, list on `/scan` and dashboard. Unsent scans last until the app is reloaded or closed, as the maintainer decided | `ScanPageTests.ScanMadeOfflineIsResolvedLater`; `UnresolvedScanQueueTests`; `UnresolvedScanApiTests` |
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
  - Any signed-in user can resolve and dismiss every scan.
- No unique index on the ISBN: two devices can record the same book offline, and rejecting the second command would only produce an error nobody can act on. The client groups by ISBN and resolves or dismisses all open scans of it.
- Deleting a volume leaves resolved scans as they are; they are not shown anywhere.

**Client, data layer**

- `CollectionState`, `CollectionStore` (`GetUnresolvedScans()`: not deleted and not resolved; upsert), `CommandProjection` with the same rules as the handler.
- `Features/Metadata/MetadataClient` (new, scoped): `LookupAsync(isbn, cancellationToken)` returns found, unknown (`404`) or failed (everything else, also timeout and unreadable body); `StoreCoverAsync(isbn, id)` returns whether `PUT /api/metadata/covers/{isbn}/{id}` answered `201` or `204`. Follow the error handling of `AniListSearchClient`. Pages may use it, because it changes nothing in the collection.

**Client, `Features/Scan`: state of an unresolved scan**

`UnresolvedScanQueue` (scoped service) is the only owner of everything about an ISBN that is not in the store: the unsent create command, a failed dismissal, and an assignment that is running, unanswered or rejected. `VolumeAssigner` and `ScanSession` both use it, and it knows neither of them.

`UnresolvedScanOverview` merges store and queue into one entry per ISBN, newest first: every ISBN with an open scan in the store, an entry in the queue, or an unanswered assignment. Where both know an ISBN, the queue wins, because the store already shows a command that is still being sent. `/scan` and the dashboard read only this overview.

| State of an entry | When | Text (key) | Actions |
|---|---|---|---|
| Being sent | The create command is running | `Scan.Sending` | None, until the answer |
| Stored | The server has the scan | `Scan.Stored`: it was added to the unresolved scans | Assign, dismiss |
| Not sent | The server did not answer | `Scan.NotSent`: not sent yet, and lost if the app is reloaded or closed while offline | Try again, assign, dismiss |
| Rejected | The server rejected the create command | `Scan.NotStored` | Try again, assign, dismiss |
| Assignment unconfirmed | The server did not answer the assignment | `SeriesDetail.Unconfirmed` | Try again (repeats the assignment) |

- **One text for every place:** the state text is created in one helper and shown on the result card directly after the scan, in the list, and in the dashboard section. The card therefore never claims that a scan was kept while it is unsent or rejected. `Scan.UnknownReceiveHint` is removed. The card is inside the `role="status"` region, so a change of the state is announced.
- **Recording:** does nothing if the ISBN already has an open scan or an entry in the queue. Otherwise dispatches the create command. `Applied` or `Duplicate` removes the entry. Without an answer, the same instance is kept, unless the pull of the dispatcher has shown that the scan is stored. Kept commands are sent again when `ConnectivityService.Changed` reports a connection and with "Try again". Never two runs at once.
- **Rejected:** is not sent again automatically, because the same command would be rejected again. "Try again" creates a new command. The entry stays until then, so no scan disappears without the user seeing it.
- **Dismissing:** dispatches `DismissUnresolvedScan` for all open scans of the ISBN. An unsent or rejected scan is only removed from the queue. If the server does not answer or rejects the command, the entry stays and says so; the next tap sends new commands, because dismissing twice is harmless. There is no confirmation: scanning the book again brings the entry back.
- **Resolving:** the queue creates the commands for a volume: its unsent create command if there is one, then `ResolveUnresolvedScan` for every open scan of the ISBN including the unsent one. A rejected scan is not part of them; its entry is dropped once the assignment has succeeded. After the answer, the queue drops its create command, so the resolved ISBN does not remain as unsent.

**Client, `Features/Scan`: proposal**

`VolumeProposals` (pure, over `CollectionStore` and `IsbnMetadataResponse`). Its rule: **it only preselects what is unambiguous; everything else is listed and the user chooses.** One tap assigns and receives, so an arbitrary preselection would put the ISBN on a wrong volume.

- **Series:** compare the titles (romaji, English, native) with `SeriesTitle`, or with `Title` if there is none, ignoring case, diacritics, width and punctuation. Ranks: (1) equal; (2) all words of one contained in the other; (3) at least one shared word of four or more letters.
  - Only rank 1 preselects, and only if exactly one series has it. A manga and the light novel it is based on often have the same title, and the lookup does not know the type.
  - Rank 2 only lists: "Naruto" is contained in "Boruto: Naruto Next Generations".
  - Rank 3 only lists as well. It exists because the DNB has German titles and the collection does not: `9783753945811` is "Frieren - nach dem Ende der Reise", the series "Sousou no Frieren".
- **Edition:** the language comes from the ISBN group: `9783` German; `9780`, `9781`, `9798` English. Any other group preselects nothing, because there are only German and English editions. Of the editions in this language prefer those with a matching publisher (contained either way: `Carlsen Manga!` and `Carlsen`), then regular over special ones. Preselect only if exactly one remains.
- **Volume:** the only one with the looked-up number and no ISBN; "New volume" with this number if the edition has none with it; nothing if the number is unknown, if several volumes have it, or if the one with it has another ISBN.

`IsbnAssignment.razor` (one instance, keyed by ISBN, below the result region and outside its `role="status"`, so a form is not read out as a status). It is shown for the ISBN that is open, directly after a scan as well as from the list:

- Looks up when shown and online, with a loading text and cancellation on disposal. Shows cover (`<img src="api/metadata/covers/{isbn}">` if `CoverImageUrl` is set, hidden on `onerror`), title, publisher and release date as far as known.
- Form:
  - Search field (`TitleSearch`). Empty: the candidates of `VolumeProposals`, best first. With text: the editions of all matching series.
  - Select with these editions. Every entry names series, **type** (`SeriesType.*`), edition and, if known, publisher, so that manga and novel with the same title can be told apart, also if only one of them is recorded. Without a preselection it starts with "Choose an edition", and the button that assigns is disabled.
  - Select with the volumes of the edition without ISBN (number, label, status) plus "New volume", and a number field for a new volume.
  - A text says if the volume with the looked-up number already has another ISBN.
  - The form stays usable if nothing was found or the lookup failed; then the lookup can be repeated.
- The button says what happens: "Assign and receive"; "Assign ISBN" if the selected volume is already received; "Create and receive" for a new volume.
- **Actions for the scan itself**, next to the form and also available offline: "Dismiss", "Later" (closes the assignment; the entry is then in the list) and, depending on the state, "Try again". So a book scanned by mistake can be dismissed at once, and "Assign" in the list has a way back.
- No series or edition is created here. If none fits, a link leads to `/series/new`; the scan stays in the list.
- Which view is shown, in this order:
  1. An assignment of this ISBN is running or unanswered: only its state and "Try again" or "Later". This wins over the store, because only the answer decides whether the book still has to be received.
  2. A volume already has the ISBN (assigned elsewhere or on its page): this volume with "Receive", which calls `ScanSession.Receive` and so resolves the scan; if it is already received, "Remove from the list", which resolves the scan without changing the volume.
  3. Otherwise lookup and form. After a rejected assignment with the reason above the form.
- Offline the lookup and the form show `Common.OnlineOnly`, and the buttons that assign are disabled.
- Buttons use `ControlLock`.

**Client, `Features/Scan`: assigning and receiving**

`VolumeAssigner` (scoped service, so an assignment finishes if the user leaves the page or scans the next book):

1. Wait until a running create command of the ISBN is answered.
2. For a new volume with a cover: `StoreCoverAsync` with a new UUID v7. If this fails, continue without a cover and say so on the result card, because a missing cover must not block a receipt.
3. Dispatch in one request: `UpdateVolume` or `CreateVolume`; `SetVolumeCover` (base version 1); the commands of the queue that resolve the scan. An existing volume keeps all other values, also a missing cover, as the maintainer only asked for the cover of created volumes. A new volume gets number, ISBN and, only if the source knows the full day, the release date.
4. Outcome. Only the volume command decides whether the assignment succeeded; `Duplicate` and `Conflict` count as success.
   - No answer, but the store shows after the pull that the chosen volume has the ISBN: success.
   - No answer otherwise: the queue keeps the same instances for this ISBN. The list shows the entry as unconfirmed, also after the user has scanned another book or left the page. "Try again" sends them again.
   - Rejected: the queue keeps only the reason. `DuplicateIsbn`: after the pull the store knows the volume that has the ISBN, so view 2 is shown.
5. Success: `ScanSession.ReceiveAssigned(isbn)`. Only now, so a rejected assignment never receives a volume, and the date of receipt is the time of the confirmation.

`ScanSession`:

- `Receive` of an unknown ISBN also records the scan in the queue.
- `Receive` of a known ISBN, with the outcome `Received` or `AlreadyReceived`, also completes the scans of the ISBN: if the overview has an entry for it, drop an unanswered assignment and dispatch the resolve commands of the queue in a request of their own. They are not part of `ScanReceipt.Commands`, because those prove that the receipt is an own one. Without an entry nothing more is sent than today. If this request fails, the entry stays and shows view 2.
- `ReceiveAssigned(isbn)` reuses the decision of `Receive`, based on the store after the answer:
  - Volume not received: the same receipt as by a scan, with the existing undo.
  - **Volume already received** (recorded by hand without an ISBN): no `MarkVolumeReceived`, no receipt and no undo; `ReceivedAt` stays. The outcome is `AlreadyReceived`, with the text `Scan.IsbnAssigned` ("The ISBN was assigned. The volume was already received."), because `Scan.AlreadyReceived` says that nothing was changed.
  - It replaces `LastResult` only if the mode is Receive and the result is empty or has this ISBN, so it neither hides the next scanned book nor leaves a result behind in Check.
  - It gives no sound: the sounds are for scanning without looking at the screen, and the result follows a tap.
- `Open(isbn)` shows an entry of the overview as current result, which opens `IsbnAssignment` for it. `Close(isbn)` removes the result after "Later" or a dismissal.

`UnresolvedScanList.razor`: below the receipts, only in Receive, because Check changes nothing. Entry: ISBN, date of the scan, state text and the actions of the table above. The ISBN open in `IsbnAssignment` is left out, because state and actions are shown there. "Assign" calls `Open` and moves the focus to the heading of the assignment, which is above the list.

`ScanPage`: `[SupplyParameterFromQuery] Isbn`. `/scan?isbn=…` is evaluated once, as soon as `Store.IsLoaded` is true, so it also works after a reload. It switches to Receive and opens the entry; if there is none, the page is shown as usual. The address is then replaced by `/scan`, so that going back later does not open the entry over a newer result. State that moves buttons (revision of the queue, open ISBN) belongs into `GetControls`.

**Client, dashboard:** third section "Unresolved scans" after the overdue deliveries, entry with ISBN, date and, unless it is stored, the state text; link to `scan?isbn=…`. The empty text also depends on the section.

**Client, volume page:** button "Assign ISBN by scanning" opens the new `VolumeDetailEditor.ScanIsbn` with `BarcodeScanner`. After a scan it shows the ISBN, which one it replaces if there is one, and "Save" and "Cancel". An ISBN of another volume, or the one the volume already has, is reported without sending. Saving uses the new `VolumeCommands.AssignIsbn(volume, isbn)`, an `UpdateVolume` with all other values unchanged. The confirmation is there because a wrong book in front of the camera would otherwise overwrite an ISBN. It does not resolve an open scan of this ISBN: that book may still have to be received. Scanning it again in Receive or opening the entry completes it.

### Data and migrations

- `UnresolvedScan : EntityBase` with `Isbn` (required, length 13), `ScannedAt`, `UserId` (FK `app_users`), `ResolvedVolumeId` (optional FK `volumes`); `UnresolvedScanConfiguration`; `DbSet`.
- Migration `AddUnresolvedScan` with `CreateChangeSequenceTrigger("unresolved_scans")` and the drop in `Down`. Run `reihitsu-format` over it.

### Localization and configuration

No settings. Keys in `en` and `de` (names may be adjusted, both languages together):

- New: `Scan.UnresolvedScans`, `Scan.ScannedOn`, `Scan.Assign`, `Scan.Dismiss`, `Scan.Later`, `Scan.Sending`, `Scan.Stored`, `Scan.NotSent`, `Scan.NotStored`, `Scan.DismissFailed`, `Scan.IsbnAssigned`, `Dashboard.UnresolvedScans`, `VolumeDetail.ScanIsbn`, `VolumeDetail.ReplacesIsbn`, `VolumeDetail.SameIsbn`.
- New under `IsbnAssignment.*`: heading, loading, unknown, failed, search, edition, choose an edition, volume, new volume, number has another ISBN, no matching series, add series, assign and receive, assign only, create and receive, receive, remove from the list, cover missing.
- Removed: `Scan.UnknownReceiveHint`, replaced by the texts of the states.
- Reused: `SeriesType.*`, `Common.TryAgain`, `Common.OnlineOnly`, `SeriesDetail.Unconfirmed`, `SeriesDetail.NotSaved`.

Buttons in lists need an accessible name with the ISBN.

### Concept and documentation

- `concept.md` 6.1: add unresolved scans to the entities whose writers take the lock first. 6.2: `ResolvedVolumeId` optional, `UserId` is who scanned; dismissing is a soft delete; open means neither; every user sees, resolves and dismisses all unresolved scans.
- 7.1: assigning the ISBN of an unresolved scan also receives the volume **if it is not received yet**, with the time of the confirmation; the undo restores the status and keeps the ISBN and a created volume. A volume that is already received only gets the ISBN and keeps `ReceivedAt`, as the existing rule says.
- 8.2: the cover is shown with the proposal and stored for created volumes.
- 8.4: every unknown ISBN scanned in Receive is stored as unresolved scan at once, online and offline, and confirming the proposal resolves it. This replaces "online, the metadata lookup proposes a volume to assign; offline, an `UnresolvedScan` is created". Also: how the proposal works and that only an unambiguous match is preselected; that an unsent scan is lost if the app is reloaded or closed offline; that scanning a known ISBN in Receive resolves its open scans, also if the volume is already received.
- 9: feed, command names, and that assigning is online-only, while recording and dismissing are not.
- 10: row `/` (entry and link); row `/scan`: the list of unresolved scans is part of Receive, like the list of receipts, and its actions; row `/volumes/{id}`.
- `architecture.md`: "Unknown ISBN: both modes only show a notice. Nothing is kept or sent" is wrong afterwards; describe the queue as owner of the local state, the assigner, and the order assign, then receive. Extend the lists in "Path of a command", "Commands that depend on each other" (`IsbnMismatch`) and "Path of a pull".

### Tests

`Tsundoku.Client.Tests`

- `Features/Scan/VolumeProposalsTests`:
  - `One piece` 26 from the DNB preselects series "One Piece", German edition, volume 26.
  - Manga and light novel with the same title: both listed first, none preselected.
  - "Naruto" with only "Boruto: Naruto Next Generations" recorded: listed, not preselected; with both recorded, "Naruto" is preselected.
  - `Frieren` is listed first but not preselected.
  - A German ISBN never preselects an English edition; an ISBN of another group preselects nothing; publisher and special edition decide; two remaining editions preselect none.
  - Number missing, not recorded, recorded twice, or with another ISBN.
- `Features/Scan/UnresolvedScanQueueTests`: no answer keeps the scan; the same `CommandId` is sent again after the connection returns and on retry; an unanswered scan the pull shows as stored is not kept; no second scan for the same ISBN; no parallel runs; a rejected scan stays as rejected, is not sent when the connection returns, and gets a new command on retry; the resolve commands include an unsent scan, which is dropped after the answer.
- `Features/Scan/ScanPageTests`, state and dismissal:
  - Unknown ISBN is recorded and looked up, and the card says that it was added.
  - `OfflineScanSaysThatItCanBeLost`: directly after **one** offline scan, without a second one, the page shows the hint and "Try again" and does not say that the scan was added. The same for a rejected scan with its own text.
  - `OpenScanIsDismissed`: directly after the scan, online and unsent; the result is empty and the entry is gone. Dismiss from the list; a failed dismissal keeps the entry and says so.
  - "Later" puts the entry into the list; "Assign" opens it again.
  - `ScanMadeOfflineIsResolvedLater`: scan offline, scan another book, connection returns, open from the list, assign; afterwards neither list nor dashboard overview has the entry.
- `Features/Scan/ScanPageTests`, assignment:
  - `ProposedVolumeIsAssignedAndReceived` (commands, order, receipt with undo).
  - `AssigningReceivedVolumeKeepsReceipt`: the button says "Assign ISBN"; only `UpdateVolume` and `ResolveUnresolvedScan` are sent; `ReceivedAt` is unchanged, no receipt is listed, and the card does not say that nothing was changed.
  - The edition select names the type; without a preselection the assign button is disabled.
  - A new volume gets ISBN, full release date and cover; a partial date is left out; a failed cover still creates the volume.
  - A rejected assignment neither receives nor resolves.
  - An unanswered assignment repeats the same commands, also after another book was scanned and the page was left; if the pull shows that it is stored, the volume is received without a repetition.
  - While an assignment is unanswered, "Try again" is shown even if a later pull brings a volume with the ISBN.
  - A book scanned during an assignment keeps its result.
  - Offline disables assigning and sends no lookup.
- `Features/Scan/ScanPageTests`, page:
  - `ScanOfKnownIsbnResolvesOpenScan`: for a volume that is received by the scan, whose undo is still offered, and for one that is already received. "Receive" and "Remove from the list" for a volume that already has the ISBN resolve as well.
  - `?isbn=` opens the entry, also from Check and if the collection is loaded after the page; it is not opened a second time.
  - Check still sends nothing and shows no list.
  - `UnknownIsbnShowsHintAndSendsNothing` asserts replaced behavior and is adapted.
- `Features/Metadata/MetadataClientTests`: mapping of every status and failure.
- `Features/Dashboard/DashboardPageTests`: section, link, hint for an unsent scan, hidden when empty.
- `Features/Volumes/VolumeDetailPageTests`: scanned ISBN is saved after confirmation with all other values kept; ISBN of another volume is not sent.
- `Features/Sync`: `CollectionServerStub`, `SyncTestData.CreateCommandsOfEveryType`, `CommandProjectionTests`, `SyncCommandValidatorTests`, `SyncCommandSerializationTests`, `CollectionStoreTests`.

`Tsundoku.Server.Tests` (integration, run in CI)

- `Features/Sync/UnresolvedScanApiTests`: create, resolve, dismiss; `ScannedAt` with an offset; `IsbnMismatch` after a rejected assignment leaves the scan open; another user can resolve; unavailable scan and volume.
- `Features/Metadata/IsbnAssignmentApiTests.GermanVolumeIsAssignedViaDnb`: recorded answer of `9783551756367`, lookup with `MetadataClient`, `VolumeProposals`, commands; exactly volume 26 of the German edition gets the ISBN.
- `ClientSynchronizationTests.ProjectionMatchesServerForUnresolvedScans`; `ChangeFeedApiTests`; `CollectionSnapshot`; `SyncCommandFactory`. The factory uses a fixed `ScannedAt` in whole seconds: PostgreSQL stores microseconds, .NET has ticks of 100 ns, so the current time would differ between projection and server. The app does not truncate the value, because the next pull replaces it and no user sees the difference.
- Without Docker: `TsundokuDbContextTests` checks migration and model.

Layout check in Chromium as in `00-lead.md`: `/scan` with a proposal, with a new volume, with two candidates of the same title, with list and receipts, and directly after an offline scan; `/` with the new section; `/volumes/{id}` with the scan form. Phone and desktop width, `en` and `de`, no horizontal scrolling with long titles.

### Out of scope

- Keeping unsent scans after a reload (#38, #39).
- Creating a series or edition from the lookup; the issue only names the volume.
- Filling the missing cover or release date of an existing volume.
- Unresolved scans or lookups in Check, which only reads the local store (concept 8.4).

### Open questions

_None._

### Notes

- `#33` and `#35` are closed; the endpoints of #124 are on the branch and need no change.
- The cover endpoints repeat the lookup. If a source failed, the result is not cached, so showing and storing the cover can each take up to 30 seconds. `VolumeAssigner` shows progress meanwhile.
- The server accepts several volumes with the same number, so the form selects a volume and not only a number.
- If a scan is unsent because only the answer was lost, and it is dismissed before the connection returns, it can reappear with the next pull and be dismissed again. Nothing else is lost by this.
- If an unanswered assignment of a new volume was stored only in part and the book is then scanned again, the volume is received and can be without its cover.

### Revision

Every finding of `03-plan-reviewer.md` is adopted.

| Finding | Addressed by |
|---|---|
| 1 (blocking): warning missing for the open ISBN | Table of states with one text for card, list and dashboard; "Try again" also in `IsbnAssignment`; a rejected scan stays visible instead of being dropped; `Scan.UnknownReceiveHint` removed. Test `OfflineScanSaysThatItCanBeLost` after a single scan |
| 2 (blocking): open scan cannot be dismissed | "Dismiss" and "Later" in `IsbnAssignment`, also offline. Test `OpenScanIsDismissed` |
| 3 (blocking): volume already received | `ReceiveAssigned` reuses the decision of `Receive`: outcome `AlreadyReceived`, no receipt, own button and result text; concept 7.1 limited to volumes that are not received. Test `AssigningReceivedVolumeKeepsReceipt` |
| 4 (blocking): ambiguous series | Only a single equal match preselects; rank 2 only lists; the type is always shown. Tests for manga and novel with the same title and for the spin-off |
| 5 (note): scan stays open if the book is received another way | `ScanSession.Receive` resolves open scans for both outcomes, and so does "Receive" in the assignment. Concept 8.4. Test `ScanOfKnownIsbnResolvesOpenScan` |
| 6 (note): owner of two states | `UnresolvedScanQueue` owns both; the unanswered assignment wins over the store; `ScanMadeOfflineIsResolvedLater` asserts that the entry is gone |
| 7 (note): `?isbn=` before the collection is loaded | Evaluated once after the load, then removed from the address. Test added |
| 8 (note): list only in Receive | Named in the change of the row `/scan` in concept 10 |
| 9 (note): precision of `ScannedAt` | Value in whole seconds in `SyncCommandFactory`; no truncation in the app |

Changed beyond the findings, for the same reason as finding 4: editions and volumes are also only preselected if exactly one fits, and an ISBN group that is neither German nor English preselects nothing. Before, the order of creation decided.

The four maintainer answers are unchanged: 1a in the table of states and concept 8.4; 2a in `ScanSession.Receive` and concept 8.4; 3a in `VolumeAssigner` step 5 and concept 7.1; 4a in `UnresolvedScanCommandHandler` and concept 6.2.

### Follow-up candidates

- Offer the cover and release date of the lookup for an existing volume that has none.
- #39 should replace the unsent scans of `UnresolvedScanQueue` by the outbox.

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

**Decision: fixed preference for Open Library.** Measured for `01-planner.md`, comparing the `-L` cover of Open Library with the Google Books cover at `zoom=1`:

- 30 ISBNs of VIZ, Yen Press and Carlsen. Both sources had a cover for 26 of them, and the one of Open Library was larger in width and height every time: its smallest had 196x293 pixels, most had a height of 400 to 500, and one was 500x281. All covers of Google Books were 128 pixels wide and 144 to 202 high.
- The Google covers were requested by ISBN at `books.google.com`, not through the API, for which there was no key.
- The three ISBNs without a cover at Open Library have `"covers": null`, which `OpenLibraryMetadataProvider` already reads as no cover.

Rejected: comparing the real sizes needs two downloads per lookup and a parser for image dimensions. A larger image of Google Books needs another request per book and depends on the key.

- `IMetadataProvider.HasLargeCovers`: `true` only for Open Library. An explicit property instead of relying on Open Library being last, so a new provider does not change the rule by accident.
- `MetadataProviderChain.FindAsync`:
  - The first result determines all values, as before.
  - A later cover is taken over if there is none yet or if the provider has large covers. A provider without a cover never removes one that was already found.
  - The existing `return` inside the loop stays, but only applies if the provider that has just answered has large covers and returned one. It reports only the failures before the first result, as before. **Why it stays although Open Library is the last provider:** it carries the failure rule. Without it, the chain would have to remember until the end whether the cover is a large one.
  - After the loop every failure counts, so a small cover is not cached for 30 days because Open Library was unavailable. The result is returned either way.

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
- Three existing tests assert the replaced behavior:
  - `LaterProvidersAreNotAsked` becomes one of the tests above.
  - `MissingCoverIsTakenFromLaterProvider`, case Google Books: also stubs a cover at Open Library, so the address is now the one of Open Library and Open Library is asked once.
  - `ProviderWithoutResultIsSkipped`: the second lookup, which Google Books answers, now also asks Open Library, so two requests are expected instead of one. The checks of source and failures stay.
- `MetadataLookupServiceTests` (integration): a small cover after a failure of Open Library is not cached.

### Out of scope

- Replacing covers that are already stored for volumes.
- Falling back to the cover of Google Books if the image of Open Library cannot be downloaded, see the notes.

### Open questions

_None._

### Notes

- Cached results keep the smaller cover for up to 30 days, as after #124.
- A lookup that Google Books answers first now waits for Open Library, at most 10 seconds longer. The limit of 30 seconds stays.
- Open Library reset many connections during the measurement. A failed lookup there returns the small cover and is repeated next time.
- **Accepted risk:** if the lookup at Open Library succeeds and only the download of its image fails, there is no fallback to the cover of Google Books, whose address is already replaced. The proposal then shows no cover, and a new volume is created without one, which #37 says on the result card. Before, such a volume got the small cover. A cover can be added on the page of the volume. A fallback needs a second address in `IsbnMetadataResponse`, its cache entries and both cover endpoints, which is more than the issue asks for.

### Revision

| Finding | Addressed by |
|---|---|
| 10 (note): third test with replaced behavior | `ProviderWithoutResultIsSkipped` named with its new expectation |
| 11 (note): failed download of the larger image | Named as accepted risk, and a follow-up candidate |
| 12 (note): early end without effect | Kept, because the existing `return` makes the failure rule simpler, which the finding names as the exception. It is described as part of the failure rule and no longer as a saving |

### Follow-up candidates

- Fall back to the smaller cover if the larger one cannot be downloaded: `MetadataEndpoints.GetCoverAsync` and `StoreCoverAsync` only know one `CoverImageUrl` and answer `502` for a `CoverImageException`.

## Whole run

- Order: #123 first, because it is small and #37 shows its covers; then #37 from the data layer to the pages.
- Docker is not available here, so the integration tests run in CI only.
- The prompt contained no intended solution or suspected cause.
- No file was changed except this handover.
