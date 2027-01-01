Role: plan-reviewer
Commit: bcc2c0a384f85458036995e260de1db599a74b96
Verdict: #35: revise; #36: approve

The sections are written per issue. "Session rule n" means the numbered rules of `ScanSession` in `02-planner.md`, #35.

## #35

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Session rule 3; test `UnansweredReceiptIsRepeatedWithSameCommand` ("also through a rescan") | A rescan can end without the volume being received, although the book was scanned in Receive. (a) The rule repeats the commands of any unconfirmed entry, also if they are the undo: the scan then sends the undo again. (b) If they are the receipt, the repeated `CommandId` can be a duplicate, and rule 4 counts that as confirmed although the volume is not `Received`. Both break the first criterion. | (a) Undo of a receipt: the answer and the pull are lost, so the entry is `Unconfirmed`; the pull of the next scan brings the stored undo and the store shows `Ordered`. The same happens at once if only the first of the two undo commands was stored, because each command has its own transaction. Scanning the book now meets the condition "unconfirmed and not shown as received". (b) The receipt is stored, answer and pull are lost, the volume is set back to `Ordered` on its page or by another user, then the book is scanned again. `SyncCommandExecutor.ExecuteInTransactionAsync` returns `Duplicate` from the command log without calling the handler. | Check whether the special case is needed at all. A scan that always creates a new `MarkVolumeReceived` is safe: receiving a received volume keeps `ReceivedAt` and delivers no further item (concept 7.1, `VolumeCommandHandler.ChangeStatusAsync`). Repeating the same instances then stays with "Try again". Name a test that scans a book whose undo is unconfirmed and expects `Received`. |
| 2 | blocking | `ReceiveResult.cs`, session rule 4, Feedback; test `RejectedReceiptIsReported` | The result card keeps saying "Marked as received" after the receipt was rejected or stayed unanswered. The outcome is fixed at the scan, and the problem is only kept in the `ScanReceipt`, which is shown in the list further down. With a pile of books the card is what the user looks at, so it confirms a receipt that did not happen; the list contradicts it. No test covers the card in this case. | The plan gives `ReceiveResult` only ISBN, outcome and volume ID, and removes the last result only after an undo. On failure `CollectionStore.Discard` puts the volume back to its old status. The layout check only requires title and outcome of the card to be visible without scrolling, not the list. | Say what the card shows when the receipt it belongs to is `NotSaved` or `Unconfirmed`, and assert it in the tests for the rejected and the unanswered receipt. |
| 3 | note | Session rules 3 and 6 | A book can be scanned again while its undo is still running, because the view already shows the previous status. The new receipt replaces the entry; when the undo is answered, rule 6 removes "the entry, and the last result if it belongs to this volume", which would remove the new result, and the new entry too if it is looked up by volume. | `CommandDispatcher.DispatchAsync` adds the pending commands to the view before it sends them; `SyncService` runs both requests in order, so the server state is right. | Tie the cleanup to the receipt, not to the volume. |
| 4 | note | `ScanPage`: switching keeps the camera running and the last result per mode | After a switch of the mode, a book that is still in front of the camera is not raised again. Typical case: check a book, see "Ordered", switch to Receive to book it in. Nothing happens, and the page shows the older result of Receive, "Marked as received", for another book. | `BarcodeScanner.RegisterRead` renews the time of the last read with every frame, so an ISBN is only raised after 2 seconds without a read. | Consider not showing an old result after a switch, and describe in the concept or the page what the user has to do (take the book away and scan it again), or let the switch end the repeat pause. |
| 5 | note | Feedback, "the failure signal follows while the page is open" | If the user has switched to Check in the meantime, the failure sounds there although Check gives no sound, and the entry with the problem is hidden. | Session list is "Receive only"; #36 says "Check gives no sound and no vibration". | State what happens in this case. |
| 6 | note | Feedback, "The tap on 'Start camera' is always one" | It is only one if the module has been imported and `start()` has registered the listener before the tap. The import starts after the first rendering, so on a slow connection the first tap can be missed and the scans are silent until the next tap. | `ScanFeedback` "imports the module after the first rendering"; the button does not wait for it. | Accept it knowingly or make the order certain. Cover it in the Chromium check. |
| 7 | note | Tests | Two described behaviors have no named test: the feedback module is stopped when the page is left, also during the import, and a rejected undo. | `BarcodeScannerTests.LeavingPageStopsCamera` is the pattern for the first. | Add them. |
| 8 | note | New files | `ReceiveOutcome` and `ScanSignal` have the same three values, the second adds `Failed`. `ScannedVolume` repeats the markup and the lookups of `Features/Dashboard/DashboardVolume` (cover, placeholder, title, edition, child content); only the link differs. | `DashboardVolume.razor(.cs)` | One enum may do. State why the existing component does not fit, or share it. |
| 9 | note | `ScanReceiptList` | Several buttons "Try again" have the same accessible name, while "Undo" gets one with the volume. | `Scan.UndoVolume` exists, no counterpart for `Common.TryAgain` | Name the volume for both. |

### Previous findings

_N/A._

### Maintainer questions

_None._ The answers to Q1, Q3 and Q5 are met by the plan. The findings are internal.

### Checked

- Coverage: read #35, its comments (none) and `00-lead.md`. Every criterion and every scope item has a row and a named test; the hand-over of unknown ISBNs is limited to a notice as answered in Q1, and #37 describes the flow itself.
- Premise: #24 and #34 are closed. Confirmed in the code: `MarkVolumeReceivedCommand` is handled by server and projection and not created by the client; `BarcodeScanner.RaiseScannedAsync` awaits the handler per ISBN; `SyncService` keeps the order; `CollectionPage.SubmitAsync` drops a change while another is unanswered; ISBNs are 13 plain digits (`Isbn13`, `VolumeInput.ParseIsbn`, `SyncCommandValidator`); status commands are only rejected for a deleted or unknown volume; generated tones need no change of the Content Security Policy.
- Undo with two commands: traced through `VolumeCommandHandler`, `OrderItemUpdater` and `CommandProjection.SetStatus`. Leaving `Received` for `Ordered` reopens the item with the same point in time, the second status change leaves it alone, and `BaseVersion` + 1 matches the version after the first command.
- Concept: 7.1, 8.4, 9 and 10 read. The extension of 7.1 and the changes of 8.4 and 10 are listed.
- Conventions: feature folder, reads from the store, writes through `CommandDispatcher`, lock of the buttons, both languages, no setting, no inline style. No model change, so no migration.
- Tests: `CollectionServerStub`, `LoseAnswers`, `StubHttpMessageHandler.RespondAsync` and `FakeTimeProvider` allow the named cases, including the held-back answer. `OrderCommandApiTests.ReceivingDeliversOpenItem(false)` covers `MarkVolumeReceived` on the server. The two new `UndoingReceiptOfWishlistVolumeReopensItem` tests pass without a production change; they pin the coupling the undo relies on, which is useful.
- Simplicity: findings 1 and 8.
- Open questions: no decision of the maintainer is taken silently.

### Follow-up candidates

_None._

## #36

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 10 | note | Goal and `MissingVolumes` | The goal speaks of the "other" missing volumes, the approach of all. It is open whether a scanned volume that is missing itself appears in the list. If it is left out and is the only gap, the page says "Missing" and "No recorded volume of this series is missing" at the same time. | `Scan.NoMissingVolumes`; `MissingVolumesTests` does not name the case | State it (listing it matches the texts) and add the case to the tests. |

### Previous findings

_N/A._

### Maintainer questions

_None._ The answers to Q2 and Q4 are met by the plan.

### Checked

- Coverage: read #36 and its comments (none). Every criterion and scope item has a named test; `CheckSendsNoRequest` proves the lookup without a network, the persistence belongs to M5 as the criterion says.
- Premise: #34 is closed. `VolumeTile`, `VolumeStatusIcon`, `CollectionCalendar.IsPreOrdered`, `.volume-grid` and the grouping in `SeriesOverview` exist as described.
- Concept: "missing" is `NotOwned` or `Wishlist` as in 7.1; the changed wording of 8.4 follows the answer to Q4.
- Conventions: read-only from the store, both languages, no setting, no model change.
- Tests: each would fail without the change; the fixed date covers ordered and pre-ordered.
- Simplicity: reuses the tile and the calendar; no unnecessary parts found.
- Open questions: none taken silently.

### Follow-up candidates

_None._

## Whole run

- Nothing was built or run; this review is based on reading the code at the commit above.
- The prompt carried no intended solution and no expected verdict.
