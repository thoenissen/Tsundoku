Role: implementer
Commit: 13eaa29
Verdict: #35: done; #36: done

Repair round 1 for the findings of `07-reviewer.md`. The prompt carried no intended solution beyond the decision in `00-lead.md`. The suggestions of the review were checked against the code, not taken over unchecked.

## #35

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Scan/ScanSession.cs`, `ScanReceipt.cs` | `IsOwn`: whether it is certain that the scan itself has received the volume; `CanUndo` requires it | Undo per entry |
| `docs/concept.md` 7.1, 8.4, 10; `docs/architecture.md` "Scan modes" | When the undo is offered | |
| `tests/Tsundoku.Client.Tests/Features/Sync/CollectionServerStub.cs` | Answers `Conflict` if a command is based on another version than the stored one, like the server | |
| `tests/Tsundoku.Client.Tests/Features/Scan/ScanPageTests.cs` | Waiting on the dispatcher; new tests | |

### Deviations from the plan

- **`Duplicate` is treated like `Conflict`.** The plan expected "Undo" after "Try again" if the server had stored the unanswered receipt. The server then answers `Duplicate`, which hides whether the lost first answer was a conflict, and neither version nor `ReceivedAt` tells the two cases apart. Following the reason of the decision in `00-lead.md`, the undo is not offered there. The decision names no answer explicitly, so the lead should confirm this.
- This changes an expectation of the existing test `UnansweredReceiptIsRepeatedWithSameCommand`: it is now a theory, with "Undo" if the receipt was not stored before, and without if it was. No other expectation of an existing test was changed.

### Tests

New in `ScanPageTests`, 10 cases, all failing before the fix (`Failed: 10` of 1152):

- `UndoIsNotOfferedIfVolumeWasChangedBeforeScan` (3): received elsewhere, or ordered elsewhere while the page shows `NotOwned`
- `UndoIsNotOfferedIfUnconfirmedReceiptMayBeFromElsewhere` (6): received elsewhere and the answer to the scan lost; then "Try again" or another scan; stored or not; with and without a failing pull
- `UndoRestoresStatusLearnedAfterUnconfirmedReceipt`: restored the outdated `NotOwned` instead of `Ordered`

`RescanAfterUnconfirmedUndoReceivesVolume` passes unchanged in all 6 cases, with `Conflict` now answered by the stub.

### Repairs

| # | Result |
|---|---|
| 1 | `fixed`. `WaitUntilAsync` checks its condition on the dispatcher of the renderer. An answer is processed there in one piece (state, rendering, start of the lock, signal), so a test can no longer continue in between. `WaitForAnswersAsync` and `UnlockAsync` use it. Nothing in the application was changed for this. Counts under *Checks run* |
| 2 | `fixed`. A receipt is the scan's own only if the store did not show `Received` at the scan and the server answers `Applied`. A scan after an unconfirmed **undo** continues the earlier own receipt and stays undoable. A scan after an unconfirmed **receipt** does not: it takes the status the store shows now, and needs its own `Applied`. This is narrower than the exception suggested in the review, which would have offered the undo for a receipt made elsewhere (cases above with another scan) |

### Follow-up candidates

- "Undo" can still revert a later receipt of somebody else if the volume was set back **and** received again elsewhere after the scan. `CanUndo` only checks that the volume is `Received`, not that it is the same receipt, and the undo is applied even if the server answers it with `Conflict`. Found by reading the code, not reproduced. Possible basis: compare `ReceivedAt` with the value of the own receipt.

## #36

### Changes

_None._

### Deviations from the plan

_None._

### Tests

No new tests; the tests of the mode Check use the new waiting.

### Repairs

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 563 files need formatting
- `dotnet build -c Release`: 0 warnings, 0 errors
- `dotnet test -c Release --filter "Category!=Integration"`: client 1153 passed, server 350 passed, 0 failed
- Repeated runs of the final build with `/tmp/claude-0/s/046496255150/scratchpad/repair-runs/loop.sh <name> <runs> <parallel> [arguments]`:

  | Tests | Runs | At the same time | Failed runs |
  |---|---|---|---|
  | Whole client suite (1153) | 60 | 1 | 0 |
  | Whole client suite (1153) | 100 | 6, on 4 cores | 0 |
  | `ScanPageTests` (69) | 200 | 8, on 4 cores | 0 |

- Not run: all tests with `Category=Integration`, because Docker is not available. CI has to run them.

### Layout check in Chromium

No markup, style or text was changed, but a confirmed entry without a button is now common. The scripts were copied to `/tmp/claude-0/s/046496255150/scratchpad/layout-repair` and extended by this state (`received-without-undo`, `list-without-undo`; the stub answers `Conflict`). The whole check ran again at 390 x 844, 1280 x 800 and 320 x 640 in `en` and `de`: `NO PROBLEMS`. The full-page screenshots of the new list state were looked at for phone and desktop in both languages. The first run stopped at a selector of the script that expected one entry; the script was corrected, not the application.
