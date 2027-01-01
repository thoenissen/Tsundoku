Role: planner
Commit: ec09e89cf71bc82315a5b97a07a3ba3c2a34512d
Verdict: open questions

The plan is written with the recommended answers (Q1 to Q5) built in. What each question affects is named with it, so another answer changes only that part. Parts both issues share are described under #35.

## #35

### Goal

On `/scan` the user chooses between Receive and Check. In Receive, scanning a book marks its volume as received at once and completes its order item, with a sound, a vibration and the cover as feedback. The camera keeps running, so a pile of books is scanned one after another without waiting for the server. A list shows the volumes received this way, and each can be undone. A volume that is already received only produces a notice.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Scanning an ordered volume sets `Received` and marks the order item as delivered | `ScanSession` sends `MarkVolumeReceivedCommand`; server and `CommandProjection` already couple volume and item | `ScanPageTests.ScanningOrderedVolumeReceivesIt`; for the server the existing `OrderCommandApiTests.ReceivingDeliversOpenItem(false)` (integration) |
| Scanning an already received volume shows a notice instead of changing data | Status check in `ScanSession` before a command is created | `ScanPageTests.ReceivedVolumeShowsNoticeAndSendsNothing` |
| English only | Whole change | Review |
| Formatter, warning-free build, tests | Whole change | `## Whole run` |
| UI texts in `en` and `de` | Resource keys below | Existing `SharedResourcesTests` |
| Scope: mode toggle | `ScanPage`, `ScanMode` | `ScanPageTests.ModeIsSwitchedAndKept` |
| Scope: vibration/sound and cover display | `scan-feedback.js`, `ScanFeedback`, `ScannedVolume` | `ScanPageTests.OutcomeIsSignalled`, `ScanPageTests.ScannedVolumeShowsCover` |
| Scope: continuous scanning | `ScanSession` sends without blocking the scanner | `ScanPageTests.NextScanDoesNotWaitForServer` |
| Scope: session list with undo per entry | `ScanSession`, `ScanReceiptList` | `ScanPageTests.UndoRestoresVolumeAndOrderItem` and the others listed under Tests |
| Scope: unknown ISBN is handed over to the assignment flow | Only the boundary: #37 owns the flow. The page shows the ISBN with a hint (Q1) | `ScanPageTests.UnknownIsbnShowsHintAndSendsNothing` |

### Approach

**Existing parts that are reused.** `BarcodeScanner` raises `OnIsbnScanned` once per book. `MarkVolumeReceivedCommand`, its validator rule, handler and projection exist, but no client code creates the command yet. Setting `Received` back to `Ordered` already reopens the delivered item on both sides.

**`Features/Sync/CollectionStore.cs`**: add `VolumeDto? FindVolumeByIsbn(string isbn)`, which searches the volumes that are not deleted in the view, including pending commands. ISBNs are stored as 13 digits without separators, which is exactly what the scanner raises, so an ordinal comparison is enough.

**`Features/Volumes/VolumeCommands.cs`**: add two builders.

- `MarkVolumeReceivedCommand MarkReceived(VolumeDto volume)`
- `IReadOnlyList<SyncCommand> UndoReceipt(VolumeDto volume, VolumeStatus previousStatus, bool hasDeliveredItem)`. It returns one `SetVolumeStatus` to the previous status. If the previous status was `NotOwned` or `Wishlist` and the receipt delivered an item, it returns two: first `Ordered`, which reopens the item, then the previous status with `BaseVersion` + 1. The server needs no change, because only leaving `Received` for `Ordered` reopens an item and every other change leaves items alone (Q5).

**`Features/Scan`, new:**

| File | Content |
|---|---|
| `ScanMode.cs` | `Receive` (default), `Check` |
| `ReceiveOutcome.cs` | `Received`, `AlreadyReceived`, `UnknownIsbn` |
| `ReceiveResult.cs` | Record: ISBN, outcome, volume ID if known. The outcome is fixed at the scan, because the store shows `Received` right afterwards |
| `ScanReceipt.cs` | Entry of the session list: the volume as it was before the scan (which holds the previous status) with its edition and series, whether a request runs, the problem, the last commands, and whether they are the undo |
| `ScanReceiptProblem.cs` | `None`, `NotSaved`, `Unconfirmed` |
| `ScanSession.cs` | Service with mode, last result per mode, receipts, `Revision` and `Changed` |
| `ScanSignal.cs`, `ScanFeedback.cs` | Service around the JavaScript module for sound and vibration |
| `ScannedVolume.razor(.cs)` | Cover (`media-summary__cover`, placeholder if missing as on the other pages), title linked to `volumes/{id}` through `VolumeText.GetTitle`, edition, child content |
| `ReceiveResultCard.razor(.cs)` | Card for the last Receive result |
| `ScanReceiptList.razor(.cs)` | Session list; raises `OnUndone` and `OnRetried` |

**`ScanSession`** is registered as scoped in `Program.cs` and `ClientTestContext`, like `OrderFilter`. Mode and list therefore last until the app is reloaded or closed, also when the user opens a volume from the list and comes back, and a request outlives the page. It injects `CollectionStore` and `CommandDispatcher`, which `DataAccessConventionTests` allows. `CollectionPage` is not used: it sends one change at a time and drops a scan that arrives while another is unanswered.

Rules of the session:

1. A received ISBN is looked up in the store. Unknown: result only. Status `Received`: notice only. Otherwise a receipt is added at the top and the command sent. Every other status is accepted, because a volume can be received without an order.
2. The scan handler does not wait for the server. `BarcodeScanner` awaits its handler once per ISBN, so waiting would delay a second book in the same image until the first is answered, or until the timeout without a network. `SyncService` keeps the order of the requests.
3. There is one receipt per volume. A new receipt replaces the earlier one of the same volume. If the earlier one is unconfirmed and the store does not show the volume as received, the scan repeats its commands instead.
4. Answered and not rejected: confirmed. Rejected: `NotSaved`, which only happens when the volume was deleted; the entry still shows its title from the snapshot. No answer: the dispatcher has pulled; if the store now shows the wanted status, the change counts as confirmed, otherwise `Unconfirmed` with "Try again", which sends the same command instances (`CommandId` stays).
5. Undo is offered when the receipt is confirmed, no request runs and the store still shows the volume as `Received`. It uses the current version from the store. `hasDeliveredItem` is true if an order item of the volume has `DeliveredAt` equal to `ReceivedAt`.
6. A successful undo removes the entry, and the last result if it belongs to this volume. The wanted status of an undo is the previous status, so an undo of which only the first of two commands arrived is repeated.

**`ScanPage.razor(.cs)`**:

- Loading indicator or load failure with reload until `Store.IsLoaded`, as on the other pages; the scanner is not shown before. Otherwise every ISBN would look unknown.
- Order: heading, mode toggle, scanner, result, session list (Receive only). The toggle is a `role="group"` with two `aria-pressed` buttons. Switching keeps the camera running and the last result of the other mode hidden.
- The result sits in a `role="status"` region that exists from the start. The session list is outside it.
- Undo and "Try again" are locked with `ControlLock` for a moment after every change of the session: a new entry moves the list under the finger. `GetControls` contains `Store.IsLoaded`, `Store.HasLoadFailed` and `ScanSession.Revision`.
- It subscribes to `Store.Changed` and `ScanSession.Changed` and unsubscribes in `Dispose`.

**Feedback.** `wwwroot/js/scan-feedback.js` has no dependency and plays generated tones with Web Audio, so there is no audio file and no change to the Content Security Policy. `start()` listens for taps (capture phase) and creates or resumes the `AudioContext` in them, because browsers, above all iOS, only allow sound after a gesture. The tap on "Start camera" is always one. `signal(name)` plays a short high tone with a short vibration for success, two low tones with a double vibration for everything else. `stop()` removes the listener and closes the context. `navigator.vibrate` is called only where it exists; Safari on iOS does not have it, so there only the sound remains. Errors never reach the page. `ScanFeedback` imports the module after the first rendering; it must cope with the page being left during the import, as `BarcodeScanner` does.

The signal is given at the scan, not after the answer. If a receipt ends as `NotSaved` or `Unconfirmed`, the failure signal follows while the page is open.

**`wwwroot/css/app.css`**: toggle with the pressed style shared with `.volume-status-buttons`, a card for the result, entries of the session list with the button beside or below the text. `.scan-result` is replaced. No inline styles.

### Data and migrations

_None._

### Localization and configuration

New keys; `Scan.LastIsbn` is removed because nothing uses it any more.

| Key | en | de |
|---|---|---|
| `Scan.Mode` | Scan mode | Scanmodus |
| `ScanMode.Receive` | Receive | Empfangen |
| `ScanMode.Check` | Check | Prüfen |
| `Scan.Received` | Marked as received | Als erhalten markiert |
| `Scan.AlreadyReceived` | Already received. Nothing was changed. | Bereits erhalten. Es wurde nichts geändert. |
| `Scan.UnknownIsbn` | No volume has the ISBN {0}. | Kein Band hat die ISBN {0}. |
| `Scan.UnknownReceiveHint` | Nothing was changed. Enter the ISBN on the page of the volume, then scan the book again. | Es wurde nichts geändert. Trage die ISBN auf der Seite des Bandes ein und scanne das Buch dann erneut. |
| `Scan.Receipts` | Received by scanning | Per Scan erhalten |
| `Scan.Undo` | Undo | Rückgängig |
| `Scan.UndoVolume` | Undo receipt of {0} | Erhalt rückgängig machen: {0} |

`Scan.UndoVolume` is the accessible name of the button. Reused: `SeriesDetail.NotSaved`, `SeriesDetail.Unconfirmed`, `Common.TryAgain`, `Collection.LoadFailed`, `VolumeStatus.*`. No settings.

### Concept and documentation

- `docs/concept.md` 7.1: undoing a receipt made by scanning restores the previous status and reopens the item this receipt delivered, whatever the previous status was (Q5).
- `docs/concept.md` 8.4, Receive: already received volume shows a notice; feedback at the scan, sound everywhere and vibration where supported; session list with undo. The sentence on the unknown ISBN stays, because it describes the target of #37.
- `docs/concept.md` 10, `/scan`: both modes, the session list, how long it is kept, and the lock of the buttons. The unresolved scans stay mentioned.
- `docs/architecture.md`, section "Barcode scanner": new part on the scan modes (why `ScanSession` and not `CollectionPage`, the sound after a tap, where an unknown ISBN ends).

### Tests

`tests/Tsundoku.Client.Tests/Features/Scan/ScanPageTests.cs`, rewritten on `CollectionServerStub`; `ScannedIsbnIsShown` is replaced because its text no longer exists:

- `ScanningOrderedVolumeReceivesIt`: exactly one `MarkVolumeReceivedCommand` with ID and version; volume `Received`; item `DeliveredAt` equals `ReceivedAt`; result and list show the title.
- `VolumeWithoutOrderIsReceived` (theory `NotOwned`, `Wishlist`).
- `ReceivedVolumeShowsNoticeAndSendsNothing`: no command, `ReceivedAt` unchanged, no entry.
- `UnknownIsbnShowsHintAndSendsNothing`: ISBN and hint, no command, no entry.
- `NextScanDoesNotWaitForServer`: with the first answer held back, a second book is shown as received; after the release both commands were sent in order.
- `RescanOfSameBookIsNotSentTwice`.
- `UndoRestoresVolumeAndOrderItem` (theory over `Ordered`, `Wishlist`, `NotOwned`, each with an open item): previous status, item open, `ReceivedAt` empty, entry gone.
- `UndoIsNotOfferedAfterVolumeChangedElsewhere`.
- `UnansweredReceiptIsRepeatedWithSameCommand`: also through a rescan; same `CommandId`.
- `LostAnswerOfStoredReceiptCountsAsReceived`: `LoseAnswers` with a successful pull.
- `RejectedReceiptIsReported`: entry keeps its title, no undo, failure signal.
- `UnansweredUndoIsRepeatedWithSameCommands`.
- `ButtonsAreLockedAfterScan`: with `FakeTimeProvider`.
- `SessionIsKeptWhenPageIsLeft`, `ModeIsSwitchedAndKept`.
- `OutcomeIsSignalled` (theory: received, already received, unknown): calls to the stubbed module; `FailingFeedbackDoesNotStopScanning`.
- `ScannedVolumeShowsCover`: image, and placeholder without one.
- `LoadingIsShownUntilCollectionIsLoaded`, `LoadFailureOffersReload`: no scanner in either.

`Features/Volumes/VolumeCommandsTests.cs` (new): `UndoReceipt` returns one or two commands with the right versions.

`Features/Sync/CollectionStoreTests.cs`: `FindVolumeByIsbn` finds a volume, ignores deleted ones, and follows a pending change of the ISBN.

Undo with two commands on both sides of the coupling:

- `Features/Sync/OrderProjectionTests.cs`: `UndoingReceiptOfWishlistVolumeReopensItem`.
- `tests/Tsundoku.Server.Tests/Features/Sync/OrderCommandApiTests.cs`: the same name (integration, CI only).

### Out of scope

- Metadata lookup, assigning an ISBN, creating a volume, `UnresolvedScan`, the list of unresolved scans and scanning on the volume page: #37.
- Persisting commands or the list across a reload: milestone M5.

### Open questions

**Q1. What does Receive show for an unknown ISBN until #37 exists?** The assignment flow is not part of this run. It matters in practice: volumes are created without an ISBN, so at first many scans are unknown.

- A (recommended): a notice with the ISBN, its own sound, and the hint to enter it on the page of the volume. Nothing is kept, so with a pile of books the user has to put this book aside. #37 replaces the hint with its flow.
- B: additionally keep unknown ISBNs in the session list. The user finds them at the end of the pile, but the list becomes a provisional version of the unresolved scans of #37.

**Q3. How is a scan signalled in Receive?** The issue says "vibration/sound". iPhones offer web apps no vibration.

- A (recommended): always sound, plus vibration where supported, without a setting; the volume of the device controls it.
- B: vibration where supported, sound only elsewhere. Quiet on Android, but easier to miss.
- C: as A with a switch for the sound on the page. One more control to keep and explain.

**Q5. What does undo do with an order item if the volume was not `Ordered` before the scan?** Rare: an open item exists although the volume was set to `Wishlist` or `Not owned` by hand. Receiving delivers this item, and section 7.1 of the concept reopens it only when the volume goes back to `Ordered`.

- A (recommended): undo restores everything, so the item is open again. Extends 7.1 by one sentence.
- B: follow 7.1 literally. The volume gets its old status, but the order keeps showing the item as delivered.

### Notes

- Dependencies #34 and #24 are closed. Nothing changes on the server.
- Volumes have a cover only if someone uploaded one, so the display is often the placeholder, as on the other pages.
- Sound and vibration cannot be verified on iOS here. The pull request should ask for a check in the installed app, including the silent switch.
- There is no JavaScript test infrastructure in the repository; the module is checked in Chromium.
- Receive is the default mode because the issue names it first. Scanning in a store in the wrong mode is corrected by undo.

### Revision

_N/A._

### Follow-up candidates

_None._

## #36

### Goal

In Check mode, scanning a book in a store shows at once whether the volume is owned, ordered, pre-ordered or missing, and which other volumes of the series are missing. Nothing is changed and no request is sent, so it works without a network as soon as the collection is loaded.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Works without network once data is cached (verified in offline milestone) | `CheckResultCard` reads only from `CollectionStore` | `ScanPageTests.CheckSendsNoRequest`: every request fails after the load, the result is complete and no request was made |
| Result appears immediately after scanning | Synchronous lookup in the handler | The same test asserts right after the event, without waiting |
| English only | Whole change | Review |
| Formatter, warning-free build, tests | Whole change | `## Whole run` |
| UI texts in `en` and `de` | Resource keys below | Existing `SharedResourcesTests` |
| Scope: result card with owned, ordered / pre-ordered, missing, unknown | `CheckResultCard` | `ScanPageTests.CheckShowsStatus` |
| Scope: missing volumes of a known series | `MissingVolumes` | `MissingVolumesTests`, `ScanPageTests.CheckShowsMissingVolumes` |
| Scope: never changes data | No command is created in Check | `ScanPageTests.CheckSendsNoRequest` |

### Approach

Mode toggle, page, `ScanSession`, `ScannedVolume` and `FindVolumeByIsbn` come from #35. In Check, `ScanSession` only keeps the scanned ISBN. New in `Features/Scan`:

- `CheckResultCard.razor(.cs)`: finds the volume in the store on every rendering, so the card follows a later pull. It shows `ScannedVolume` with the icon of the status and a text:

  | Volume | Text |
  |---|---|
  | `Received` | Owned |
  | `Ordered` | Ordered, or Pre-ordered according to `CollectionCalendar.IsPreOrdered` |
  | `NotOwned` | Missing |
  | `Wishlist` | Missing, and the text of the status below it |
  | no volume with this ISBN | unknown, with the ISBN and a link to `/series` (Q4) |

- `MissingVolumes.cs`: `Create(CollectionStore store, EditionDto scanned)` returns the editions of the series with their missing volumes. Missing means `NotOwned` or `Wishlist`, as in section 7.1. The edition of the scanned volume comes first, editions without a missing volume are left out (Q2). Each query of the store reads all entities of its type, so the volumes are read once and grouped, as `SeriesOverview` does.
- Each edition is a heading with a `volume-grid` of `VolumeTile`; the tiles already show number or label and status and open the volume. If nothing is missing, a sentence says so.

The status is in the `role="status"` region. The missing volumes are below it and outside, so that a screen reader does not read a long list after every scan. Check gives no sound and no vibration: the concept names them only for Receive, and it is used in stores.

### Data and migrations

_None._

### Localization and configuration

| Key | en | de |
|---|---|---|
| `Scan.Owned` | Owned | Vorhanden |
| `Scan.Missing` | Missing | Fehlt |
| `Scan.UnknownCheckHint` | The volume can still be part of the collection without an ISBN. | Der Band kann trotzdem ohne ISBN Teil der Sammlung sein. |
| `Scan.OpenCollection` | Search the collection | Sammlung durchsuchen |
| `Scan.MissingVolumes` | Missing volumes of this series | Fehlende Bände dieser Serie |
| `Scan.NoMissingVolumes` | No recorded volume of this series is missing. | Kein erfasster Band dieser Serie fehlt. |

Reused: `Scan.UnknownIsbn`, `VolumeStatus.Ordered`, `VolumeStatus.PreOrdered`, `VolumeStatus.Wishlist`. No settings.

### Concept and documentation

- `docs/concept.md` 8.4, Check: "Unknown series" becomes an unknown ISBN (Q4); missing volumes of the series (Q2); only the local store, no change, no sound.
- `docs/concept.md` 10, `/scan`: together with #35.

### Tests

`ScanPageTests`:

- `CheckShowsStatus` (theory: received, ordered and released, ordered and not released, not owned, wishlist), with a fixed date.
- `CheckShowsUnknownIsbn`: ISBN, hint and link.
- `CheckShowsMissingVolumes`: numbers and edition names; the sentence if nothing is missing.
- `CheckSendsNoRequest`: as in the criteria; the store and the session list are unchanged.
- `CheckFollowsCollection`: a pull changes the status on the card.
- `CheckGivesNoSignal`.

`Features/Scan/MissingVolumesTests.cs` (new): both missing statuses count, ordered, received and deleted volumes do not; the scanned edition comes first; editions without a missing volume and other series are left out; volumes are sorted by number.

### Out of scope

- Starting the app and showing cover images without a network, and persisting the collection: milestone M5, as the criterion says.
- A metadata lookup for an unknown ISBN: the issue limits Check to the client store.

### Open questions

**Q2. Which missing volumes does Check list?** The issue says "for a known series also show which volumes are missing"; a series can have several editions.

- A (recommended): all editions of the series, grouped by edition, the scanned one first. Follows the issue literally; longer if the user keeps, for example, a German and an English edition.
- B: only the edition of the scanned book. Shorter, but a gap in another edition stays unseen.

**Q4. What does Check say for an ISBN no volume has?** The concept says "Unknown series", the issue "unknown". An ISBN alone does not tell whether the series is unknown: the volume, even an owned one, may be recorded without its ISBN, which is common until #37.

- A (recommended): "No volume has the ISBN …", the hint that the volume can still be in the collection without an ISBN, and a link to the search of the collection. Changes the wording of the concept.
- B: "Unknown series" as in the concept. Shorter, but it can be wrong and lead to buying a volume twice.

### Notes

- #34 is closed.
- "Missing" can only mean recorded volumes. A volume nobody has added to an edition is not listed.

### Revision

_N/A._

### Follow-up candidates

_None._

## Whole run

- Order of work: store lookup and commands, `ScanSession`, Receive page, feedback module, Check card, styles, documents. Tests first in each step.
- Checks: `reihitsu-format --force` over the changed paths, `reihitsu-format --check`, `dotnet build -c Release`, `dotnet test -c Release --filter "Category!=Integration"`. Docker is not available here (`docker info` fails), so the integration test runs in CI.
- Layout check in Chromium against a stubbed API, in phone (390 x 844) and desktop width, in English and German. States: both modes before the camera starts; camera running with a result in Receive (received, notice, unknown) and Check (each status, unknown, long missing list); session list with long titles, "Try again" and undo. To verify: no horizontal scrolling, no cut German text, and on the phone the title and outcome of a result are visible without scrolling while the camera runs. Chromium can replace the camera (`--use-fake-device-for-media-stream`, `--use-fake-ui-for-media-stream`).
