Role: planner
Commit: 9f3aa8ed97ae9daad86093931f6e83423ef12016
Verdict: plan ready

This plan replaces `02-planner.md` completely. Q1 to Q5 are the maintainer's answers in `00-lead.md`; findings 1 to 10 are those of `03-plan-reviewer.md`. Parts both issues share are described under #35.

## #35

### Goal

On `/scan` the user chooses between Receive and Check. In Receive, scanning a book marks its volume as received at once and completes its order item, with a sound, a vibration and the cover as feedback. The camera keeps running, so a pile of books is scanned one after another without waiting for the server. A list shows the volumes received this way, and each receipt can be undone. A volume that is already received, or an ISBN no volume has, only produces a notice with a sound of its own. If a receipt is not saved, both the result and the list say so.

### Acceptance criteria

Tests without a class name are in `ScanPageTests`.

| Criterion | Met by | Test |
|---|---|---|
| Scanning an ordered volume sets `Received` and marks the order item as delivered | `ScanSession` sends `MarkVolumeReceivedCommand`; server and `CommandProjection` already couple volume and item | `ScanningOrderedVolumeReceivesIt`, `RescanAfterUnconfirmedUndoReceivesVolume`, `RescanAfterUnconfirmedReceiptReceivesVolume`; for the server the existing `OrderCommandApiTests.ReceivingDeliversOpenItem(false)` (integration) |
| Scanning an already received volume shows a notice instead of changing data | Session rule 1 | `ReceivedVolumeShowsNoticeAndSendsNothing` |
| English only | Whole change | Review |
| Formatter, warning-free build, tests | Whole change | `## Whole run` |
| UI texts in `en` and `de` | Resource keys below | Existing `SharedResourcesTests` |
| Scope: mode toggle | `ScanPage`, `ScanMode` | `ModeIsSwitchedAndKept`, `SwitchingModeRemovesResult` |
| Scope: vibration/sound and cover display | `scan-feedback.js`, `ScanFeedback`, `VolumeEntry`; sound always, vibration where supported, no setting (Q3) | `OutcomeIsSignalled`, `ScannedVolumeShowsCover` |
| Scope: continuous scanning | `ScanSession` sends without blocking the scanner | `NextScanDoesNotWaitForServer` |
| Scope: session list with undo per entry | `ScanSession`, `ScanReceiptList` | `UndoRestoresVolumeAndOrderItem` and the other undo tests |
| Scope: unknown ISBN is handed over to the assignment flow | Only the boundary: #37 owns the flow. The page shows a notice with the ISBN and a hint, and keeps nothing (Q1) | `UnknownIsbnShowsHintAndSendsNothing` |

### Approach

**Existing parts that are reused.** `BarcodeScanner` raises `OnIsbnScanned` once per book and is not changed. `MarkVolumeReceivedCommand`, its validator rule, handler and projection exist, but no client code creates the command yet. Setting `Received` back to `Ordered` already reopens the delivered item on both sides.

**`Features/Sync/CollectionStore.cs`**: add `VolumeDto? FindVolumeByIsbn(string isbn)`. It searches the volumes that are not deleted in the view, including pending commands. ISBNs are stored as the 13 digits the scanner raises, so an ordinal comparison is enough.

**`Features/Volumes/VolumeCommands.cs`**: add two builders.

- `MarkVolumeReceivedCommand MarkReceived(VolumeDto volume)`
- `IReadOnlyList<SyncCommand> UndoReceipt(VolumeDto volume, VolumeStatus previousStatus, bool hasDeliveredItem)`. It returns one `SetVolumeStatus` to the previous status. If that is `NotOwned` or `Wishlist` and the receipt delivered an item, it returns two: first `Ordered`, which reopens the item, then the previous status with `BaseVersion` + 1. The server needs no change (Q5).

**`Features/Volumes/VolumeEntry.razor(.cs)`**: this is `Features/Dashboard/DashboardVolume`, moved and renamed because a second feature uses it now; `DashboardPage` is adapted. It already shows cover or placeholder, title, edition and child content as a link with a free `Href`, which is all the scan page needs. There is no new component for a scanned volume.

**`Features/Scan`, new:**

| File | Content |
|---|---|
| `ScanMode.cs` | `Receive` (default), `Check` |
| `ReceiveOutcome.cs` | `Received`, `AlreadyReceived`, `UnknownIsbn`, `Failed`. It is the outcome of a scan and the name of the signal; `Failed` is only signalled, never the outcome at the scan |
| `ReceiveResult.cs` | Last result of Receive: ISBN, outcome at the scan, the volume if known, and the `ScanReceipt` the outcome depends on, if there is one |
| `ScanReceipt.cs` | Entry of the session list: the `VolumeDto` as it was before the scan, the status an undo restores, whether a request runs, the problem, the last commands, and whether they are the undo |
| `ScanReceiptProblem.cs` | `None`, `NotSaved`, `Unconfirmed` |
| `ScanSession.cs` | Service with the rules below |
| `ScanFeedback.cs` | Service around the JavaScript module for sound and vibration |
| `ReceiveResultCard.razor(.cs)` | Card for the last result of Receive |
| `ScanReceiptList.razor(.cs)` | Session list; raises `OnUndone` and `OnRetried` |

**`ScanSession`** holds the mode, the last result of Receive, the last ISBN of Check, the receipts, `Revision` and `Changed`, and raises `ReceiptFailed`. Like `ScanFeedback`, it is registered as scoped in `Program.cs` and `ClientTestContext`, as `OrderFilter` is. Mode and list therefore last until the app is reloaded or closed, also when the user opens a volume from the list and comes back, and a request outlives the page. It injects `CollectionStore` and `CommandDispatcher`. `CollectionPage` is not used: it sends one change at a time and drops a scan that arrives while another is unanswered.

Rules of the session:

1. **Scan.** The ISBN is looked up in the store.
   - No volume: `UnknownIsbn`, no command.
   - The store shows `Received`, and the volume has no entry that is `Unconfirmed` without a running request: `AlreadyReceived`, no command. If the volume has an entry, the result refers to it, because the notice is only true if a receipt still running is saved.
   - Otherwise: `Received`. A new receipt with a **new** `MarkVolumeReceived` command, based on the current volume of the store, is added at the top and sent. Every other status is accepted, because a volume can be received without an order.

   An unconfirmed entry means that the shown status is not reliable, also if it is `Received`: the server may have stored an undo whose answer and pull were lost. The new command is safe in every case: for a volume that is already received it keeps `ReceivedAt` and delivers no further item. A scan never repeats old commands, neither an undo nor a receipt the command log would only answer as a duplicate.
2. **One entry per volume.** A new receipt replaces the earlier entry of the volume. If that entry was unconfirmed, the new one takes over the status its undo restores; otherwise this is the status the store shows at the scan. So an undo still leads back to the state before the first scan, also if only the first of two undo commands was stored.
3. **No waiting.** The scan handler does not wait for the server. `BarcodeScanner` awaits its handler once per ISBN, so waiting would delay a second book in the same image. `SyncService` keeps the order of the requests.
4. **Answer.** Answered and no command rejected (`Applied`, `Conflict`, `Duplicate`): confirmed. Any command rejected: `NotSaved`, which only happens when the volume was deleted; the entry offers no button. No answer (`null`): always `Unconfirmed` with "Try again", as in `CollectionPage`. The store is not used as evidence, because without a successful pull it can show an old `Received`. "Try again" sends the same command instances, because it clears up the old change and is not a new one. The problem stays visible until the repetition is answered; meanwhile the button is disabled.
5. **Undo** is offered when the receipt is confirmed, no request runs and the store shows the volume as `Received`. It uses the current version from the store. `hasDeliveredItem` is true if an order item of the volume has `DeliveredAt` equal to `ReceivedAt`.
6. **Result and undo.** The tap on "Undo" removes the last result immediately if it belongs to this volume; the rest of the undo is shown at the entry, where the user has tapped. A confirmed undo removes exactly its own `ScanReceipt` instance and nothing else. If the book was scanned again in the meantime, this entry is already replaced, and the answer changes neither the new entry nor the new result.
7. **Switching the mode** to the other one removes the last result of both modes. Entries and running requests stay.
8. `ReceiptFailed` is raised when the change started by a scan ends as `NotSaved` or `Unconfirmed`, not after "Undo" or "Try again", where the user is looking at the entry.

**`ReceiveResultCard`** shows the `VolumeEntry` with a line for the outcome. If the receipt the result refers to has a problem, the line shows this problem instead (`SeriesDetail.NotSaved` or `SeriesDetail.Unconfirmed`) in the style of an error, never "Marked as received" or "Already received". A later confirmation brings the outcome back. The card has no button: "Try again" is at the entry below, and scanning the book again works as well. The volume comes from the result, not from the store, so the card also shows a volume deleted in the meantime.

**`ScanReceiptList`** shows a `VolumeEntry` per receipt with the problem as child content, and the button beside the link, not inside it. The accessible names follow the pattern of `OrderDraftItemEntry`, text of the button and title of the volume: "Undo: ..." and "Try again: ...".

**`ScanPage.razor(.cs)`**:

- Load failure with reload, or loading indicator, as on the other pages, until `Store.IsLoaded`. Otherwise every ISBN would look unknown. The loading indicator also covers the start of `ScanFeedback` (see Feedback).
- Order: heading, mode toggle, scanner, result, session list (Receive only). The toggle is a `role="group"` with two `aria-pressed` buttons. Switching keeps the camera running.
- After a switch that removed a result, the result area shows `Scan.SwitchHint` until the next scan: a book still in front of the camera has to be taken away briefly. The switch does not end the repeat pause of the scanner on purpose: a user who checks a book in a store and then returns to Receive would otherwise receive it with the tap on the toggle.
- If the mode is Check and an entry has a problem, a line (`Scan.ReceiptProblem`) says so and refers to Receive. No buttons there, because Check changes nothing.
- The result sits in a `role="status"` region that exists from the start. The session list is outside it.
- "Undo" and "Try again" are locked with `ControlLock` for a moment after every change of the session, because a new entry moves the list under the finger. The state passed to the lock contains `Store.IsLoaded`, `Store.HasLoadFailed` and `ScanSession.Revision`.
- It subscribes to `Store.Changed`, `ScanSession.Changed` and `ScanSession.ReceiptFailed`. When the page is left, it unsubscribes, ends the lock and stops `ScanFeedback`.

**Feedback.**

- `wwwroot/js/scan-feedback.js` has no dependency and plays generated tones with Web Audio, so there is no audio file and no change to the Content Security Policy.
- `start()` listens for taps (capture phase) and creates or resumes the `AudioContext` in them, because browsers, above all iOS, only allow sound after a gesture. `stop()` removes the listener and closes the context.
- `signal(name)` takes the name of a `ReceiveOutcome`: one short high tone for `Received`, two equal medium tones for `AlreadyReceived`, two falling tones for `UnknownIsbn`, one long low tone for `Failed`. `Received` vibrates once briefly, the others twice. `navigator.vibrate` is called only where it exists; Safari on iOS does not have it.
- `ScanPage` awaits `ScanFeedback.StartAsync` (import and `start()`) in `OnInitializedAsync` and renders the scanner only afterwards. So the tap on "Start camera" always finds the listener. The module is a small file, and the decoder needs the same connection anyway. If the import fails, the scanner is shown and works silently.
- Errors never reach the page. `ScanFeedback` copes with the page being left during the import: the last call of start or stop counts.
- The signal is given at the scan, not after the answer. `Failed` follows on `ReceiptFailed` if the page is open and the mode is Receive. In Check it is silent; the line described above shows the problem.

**`wwwroot/css/app.css`**: toggle with the pressed style shared with `.volume-status-buttons`, result area, entries of the session list with the button beside or below the link. `.scan-result` is replaced. No inline styles.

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
| `Scan.SwitchHint` | If a book is still in front of the camera, take it away briefly and scan it again. | Wenn noch ein Buch vor der Kamera ist, nimm es kurz weg und scanne es erneut. |
| `Scan.ReceiptProblem` | Some changes made in Receive may not have been saved. Switch to Receive to see them. | Einige Änderungen aus „Empfangen“ wurden möglicherweise nicht gespeichert. Wechsle dorthin, um sie anzusehen. |
| `Scan.Receipts` | Received by scanning | Per Scan erhalten |
| `Scan.Undo` | Undo | Rückgängig |

Reused: `SeriesDetail.NotSaved`, `SeriesDetail.Unconfirmed`, `Common.TryAgain`, `Collection.LoadFailed`. No settings.

### Concept and documentation

- `docs/concept.md` 7.1: undoing a receipt made by scanning restores the previous status and reopens the item this receipt delivered, whatever the previous status was (Q5).
- `docs/concept.md` 8.4, Receive: already received volume shows a notice; feedback at the scan, sound everywhere and vibration where supported; a receipt that is not saved is reported at the result and in the list; session list with undo. The sentence on the unknown ISBN stays, because it describes the target of #37.
- `docs/concept.md` 10, `/scan`: both modes; the session list and how long it is kept; the lock of the buttons; switching removes the result, and a book still in front of the camera has to be taken away and scanned again; the line about problems in Check. The unresolved scans stay mentioned.
- `docs/architecture.md`, section "Barcode scanner": new part on the scan modes: why `ScanSession` and not `CollectionPage`, why a scan always creates a new command while "Try again" repeats the old ones, why the scanner waits for the feedback module, and where an unknown ISBN ends.

### Tests

`tests/Tsundoku.Client.Tests/Features/Scan/ScanPageTests.cs`, rewritten on `CollectionServerStub`; `ScannedIsbnIsShown` is replaced because its text no longer exists. "Lost" means that the answer is missing, "pull fails" that `GET /api/sync/changes` fails too.

Scan and answer:

- `ScanningOrderedVolumeReceivesIt`: exactly one `MarkVolumeReceivedCommand` with ID and version; volume `Received`; item `DeliveredAt` equals `ReceivedAt`; result and list show the title.
- `VolumeWithoutOrderIsReceived` (theory `NotOwned`, `Wishlist`).
- `ReceivedVolumeShowsNoticeAndSendsNothing`: no command, `ReceivedAt` unchanged, no entry.
- `UnknownIsbnShowsHintAndSendsNothing`: ISBN and hint, no command, no entry.
- `NextScanDoesNotWaitForServer`: with the first answer held back, a second book is shown as received; after the release both commands were sent in order.
- `RescanDuringReceiptIsNotSentTwice`: notice, one command. If this command is then rejected, the card shows the problem instead of "Already received".
- `UnansweredReceiptIsReported` (theory: stored or not stored by the server): the card shows the unconfirmed text and not "Marked as received"; entry with "Try again"; signal `Failed`.
- `UnansweredReceiptIsRepeatedWithSameCommand`: "Try again" sends the same `CommandId`; the card then shows "Marked as received" again and the entry offers undo.
- `RejectedReceiptIsReported`: the card shows the not-saved text and not "Marked as received"; card and entry keep the title; no undo, no "Try again"; signal `Failed`.

Rescan of an unconfirmed entry (finding 1). Each expects one new `MarkVolumeReceivedCommand` with a new `CommandId`, no repeated command, volume `Received` in the store and on the stubbed server, and the order item delivered exactly once:

- `RescanAfterUnconfirmedUndoReceivesVolume`, theory: undo stored and pull fails, so the store still shows `Received`; undo stored and pulled; only the first of two undo commands stored and pulled (previous status `Wishlist`); undo not stored. Undoing afterwards restores the status before the first scan.
- `RescanAfterUnconfirmedReceiptReceivesVolume`, theory: not stored; stored, pull fails, and the volume is then set back to `Ordered` on the server.

Undo:

- `UndoRestoresVolumeAndOrderItem` (theory `Ordered`, `Wishlist`, `NotOwned`, each with an open item): previous status, item open, `ReceivedAt` empty, entry and card gone.
- `UndoIsNotOfferedAfterVolumeChangedElsewhere`.
- `UnansweredUndoIsRepeatedWithSameCommands`.
- `RejectedUndoIsReported`: entry stays with the not-saved text, without a button and without a signal.
- `ScanDuringUndoKeepsNewReceipt`: with the answer to the undo held back, the book is scanned again; after the release, the new entry and the new card are still there and the volume is `Received`.

Page:

- `ButtonsAreLockedAfterScan`, with `FakeTimeProvider`; `ButtonsNameTheirVolume` for both buttons.
- `SessionIsKeptWhenPageIsLeft`, `ModeIsSwitchedAndKept`.
- `SwitchingModeRemovesResult`: in both directions the old result is gone and the hint is shown; the next scan replaces the hint; the scanner is the same instance.
- `FailureDuringCheckIsShownWithoutSignal`: held-back answer, switch to Check, then no answer: the line is shown, no signal; back in Receive the entry has its problem.
- `OutcomeIsSignalled` (theory: received, already received, unknown): the stubbed module is called with a different name for each.
- `FailingFeedbackDoesNotStopScanning` (theory: failing import, failing signal).
- `ScannerIsShownAfterFeedbackHasStarted`: no scanner while the import is pending; scanner afterwards, and `start` was called before.
- `LeavingPageStopsFeedback`, `LeavingPageDuringImportDoesNotStartFeedback`: the pattern is `BarcodeScannerTests.LeavingPageStopsCamera`.
- `ScannedVolumeShowsCover`: image, and placeholder without one.
- `LoadingIsShownUntilCollectionIsLoaded`, `LoadFailureOffersReload`: no scanner in either.

Other classes:

- `Features/Volumes/VolumeCommandsTests.cs` (new): `UndoReceipt` returns one or two commands with the right versions.
- `Features/Sync/CollectionStoreTests.cs`: `FindVolumeByIsbn` finds a volume, ignores deleted ones, and follows a pending change of the ISBN.
- `Features/Sync/OrderProjectionTests.cs` and `tests/Tsundoku.Server.Tests/Features/Sync/OrderCommandApiTests.cs` (integration, CI only): `UndoingReceiptOfWishlistVolumeReopensItem`. Both pin the coupling the undo relies on and need no production change.
- The existing `DashboardPageTests` must pass unchanged after the move of `VolumeEntry`.

### Out of scope

- Metadata lookup, assigning an ISBN, creating a volume, `UnresolvedScan`, the list of unresolved scans and scanning on the volume page: #37.
- Persisting commands or the list across a reload: milestone M5.

### Open questions

_None._

### Notes

- Dependencies #34 and #24 are closed. Nothing changes on the server.
- If a stored receipt was unanswered and somebody then set the volume back, "Try again" is a duplicate and keeps the later change. The entry is then confirmed without undo. This is right: the receipt happened and was changed afterwards. Scanning the book again receives it.
- If a whole series is deleted in the moment of a scan, the entry shows the title of the volume without the series. This is accepted; it is how `VolumeText.GetTitle` handles a missing series.
- New for the user compared to `02-planner.md`, decided internally: result removed after switching the mode, the hint after it, and the line about problems in Check.
- Volumes have a cover only if someone uploaded one, so the display is often the placeholder.
- Sound and vibration cannot be verified on iOS here. The pull request should ask for a check in the installed app, including the silent switch.
- There is no JavaScript test infrastructure in the repository; the module is checked in Chromium.

### Revision

| Finding or answer | Addressed by |
|---|---|
| 1 (blocking) | Adopted. A scan always creates a new command (rule 1); only "Try again" repeats instances (rule 4). Two gaps of the same kind are closed as well: the store can still show `Received` after a lost undo, so an unconfirmed entry never leads to the notice, and an old `Received` no longer counts as proof of an unanswered receipt. Tests: the two `RescanAfterUnconfirmed...` theories |
| 2 (blocking) | Adopted. The result refers to its receipt, and the card shows the problem instead of the outcome, also for a notice given while the receipt was running. Tests: `RejectedReceiptIsReported`, `UnansweredReceiptIsReported`, `RescanDuringReceiptIsNotSentTwice` |
| 3 | Adopted. Rule 6: the result is removed at the tap, the answer only removes its own instance. Test: `ScanDuringUndoKeepsNewReceipt` |
| 4 | Adopted: old results are removed by a switch, a hint on the page and the concept say what to do. Not adopted: letting the switch end the repeat pause, because the tap on the toggle could then receive a book that was only checked |
| 5 | Adopted. No sound in Check, a line refers to Receive. Test: `FailureDuringCheckIsShownWithoutSignal` |
| 6 | Adopted. The scanner is shown only after the feedback has started. Test: `ScannerIsShownAfterFeedbackHasStarted`; also part of the Chromium check |
| 7 | Adopted. Tests: `LeavingPageStopsFeedback`, `LeavingPageDuringImportDoesNotStartFeedback`, `RejectedUndoIsReported` |
| 8 | Adopted. One enum `ReceiveOutcome`; `DashboardVolume` is shared as `VolumeEntry`, `ScannedVolume` is dropped |
| 9 | Adopted. Both buttons name their volume with the existing pattern; the key `Scan.UndoVolume` is dropped. Test: `ButtonsNameTheirVolume` |
| Q1 | `ReceiveResultCard`, `Scan.UnknownIsbn`, `Scan.UnknownReceiveHint`, a signal of its own, rule 1 |
| Q3 | Feedback; concept 8.4 |
| Q5 | `VolumeCommands.UndoReceipt`, rules 2, 5 and 6; concept 7.1 |
| Presented without an objection: Receive is the default, mode and list last until the reload, an undone entry leaves the list | `ScanMode`, `ScanSession`, rule 6 |

### Follow-up candidates

_None._

## #36

### Goal

In Check mode, scanning a book in a store shows at once whether the volume is owned, ordered, pre-ordered or missing, and all missing volumes of the series, including the scanned one if it is missing itself. Nothing is changed and no request is sent, so it works without a network as soon as the collection is loaded.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Works without network once data is cached (verified in offline milestone) | `CheckResultCard` reads only from `CollectionStore` | `ScanPageTests.CheckSendsNoRequest`: every request fails after the load, the result is complete and no request was made |
| Result appears immediately after scanning | Synchronous lookup in the handler | The same test asserts right after the event, without waiting |
| English only | Whole change | Review |
| Formatter, warning-free build, tests | Whole change | `## Whole run` |
| UI texts in `en` and `de` | Resource keys below | Existing `SharedResourcesTests` |
| Scope: result card with owned, ordered / pre-ordered, missing, unknown | `CheckResultCard` | `ScanPageTests.CheckShowsStatus`, `ScanPageTests.CheckShowsUnknownIsbn` |
| Scope: missing volumes of a known series | `MissingVolumes` | `MissingVolumesTests`, `ScanPageTests.CheckShowsMissingVolumes` |
| Scope: never changes data | No command is created in Check, and no button there sends one | `ScanPageTests.CheckSendsNoRequest` |

### Approach

Mode toggle, page, `ScanSession`, `VolumeEntry` and `FindVolumeByIsbn` come from #35. In Check, `ScanSession` only keeps the scanned ISBN. New in `Features/Scan`:

- `CheckResultCard.razor(.cs)`: finds the volume in the store on every rendering, so the card follows a later pull. It shows `VolumeEntry`, linked to the page of the volume, with the icon of the status and a text:

  | Volume | Text |
  |---|---|
  | `Received` | Owned |
  | `Ordered` | Ordered, or Pre-ordered according to `CollectionCalendar.IsPreOrdered` |
  | `NotOwned` | Missing |
  | `Wishlist` | Missing, and the text of the status below it |
  | no volume with this ISBN | unknown, with the ISBN, the hint and a link to `/series` (Q4) |

- `MissingVolumes.cs`: `Create(CollectionStore store, EditionDto scanned)` returns the editions of the series with their missing volumes. Missing means `NotOwned` or `Wishlist`, as in section 7.1. The scanned volume is listed as well if it is missing; otherwise the page could say "Missing" and "No recorded volume of this series is missing" at the same time. The edition of the scanned volume comes first, editions without a missing volume are left out (Q2). Each query of the store reads all entities of its type, so the volumes are read once and grouped, as `SeriesOverview` does.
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

- `docs/concept.md` 8.4, Check: "Unknown series" becomes an unknown ISBN (Q4); all missing volumes of the series, including the scanned one (Q2); only the local store, no change, no sound.
- `docs/concept.md` 10, `/scan`: together with #35.

### Tests

`ScanPageTests`:

- `CheckShowsStatus` (theory: received, ordered and released, ordered and not released, not owned, wishlist), with a fixed date.
- `CheckShowsUnknownIsbn`: ISBN, hint and link.
- `CheckShowsMissingVolumes`: numbers and edition names; the sentence if nothing is missing.
- `ScannedMissingVolumeIsListed`: the scanned volume is the only gap; it is listed and the sentence is not shown.
- `CheckSendsNoRequest`: as in the criteria; the store and the session list are unchanged.
- `CheckFollowsCollection`: a pull changes the status on the card.
- `CheckGivesNoSignal`.

`Features/Scan/MissingVolumesTests.cs` (new): both missing statuses count, ordered, received and deleted volumes do not; the scanned volume is included if it is missing; the scanned edition comes first; editions without a missing volume and other series are left out; volumes are sorted by number.

### Out of scope

- Starting the app and showing cover images without a network, and persisting the collection: milestone M5, as the criterion says.
- A metadata lookup for an unknown ISBN: the issue limits Check to the client store.

### Open questions

_None._

### Notes

- #34 is closed.
- "Missing" can only mean recorded volumes. A volume nobody has added to an edition is not listed.

### Revision

| Finding or answer | Addressed by |
|---|---|
| 10 | Adopted. The scanned volume is listed if it is missing; goal, approach and concept say so. Tests: `ScannedMissingVolumeIsListed`, `MissingVolumesTests` |
| Q2 | `MissingVolumes`, `CheckResultCard`; concept 8.4 |
| Q4 | `CheckResultCard`, `Scan.UnknownIsbn`, `Scan.UnknownCheckHint`, `Scan.OpenCollection`; concept 8.4 |
| Presented without an objection: Check gives no sound or vibration | `ScanPage`, `CheckGivesNoSignal`, and finding 5 under #35 |

### Follow-up candidates

_None._

## Whole run

- Order of work: store lookup and commands, move of `VolumeEntry`, `ScanSession`, Receive page, feedback module, Check card, styles, documents. Tests first in each step.
- Checks: `reihitsu-format --force` over the changed paths, `reihitsu-format --check`, `dotnet build -c Release`, `dotnet test -c Release --filter "Category!=Integration"`. Docker is not available here, so the integration test runs in CI.
- Layout check in Chromium against a stubbed API, in phone (390 x 844) and desktop width, in English and German. Chromium can replace the camera (`--use-fake-device-for-media-stream`, `--use-fake-ui-for-media-stream`).
  - States: both modes before the camera starts; camera running with a result in Receive (received, notice, unknown, not saved, unconfirmed) and Check (each status, unknown, long missing list, line about problems in Receive); hint after a switch; session list with long titles, "Try again" and undo; the dashboard, because of the moved component.
  - To verify: no horizontal scrolling, no cut German text, and on the phone the title and outcome or problem of a result are visible without scrolling while the camera runs.
  - Feedback: with a delayed `scan-feedback.js` the scanner appears only after it has loaded; after the tap on "Start camera" the `AudioContext` is running; no errors in the console, above all none of the Content Security Policy.
- Nothing was built or run for this plan; it is based on reading the code at the commit above. The prompt carried no intended solution and no expected verdict.
