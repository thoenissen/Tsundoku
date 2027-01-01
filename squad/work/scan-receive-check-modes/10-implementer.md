Role: implementer
Commit: caeecd3
Verdict: #35: done; #36: done

Repair round 2 for #3 and #4 of `09-reviewer.md`, following the decisions in `00-lead.md`. The prompt carried no intended solution and no expected verdict.

## #35

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Scan/ScanReceipt.cs` | `ReceivedVersion` and `ReceivedAt` identify the own receipt | Undo per entry |
| `src/Tsundoku.Client/Features/Scan/ScanSession.cs` | `CanUndo` requires the own receipt to be the current one; no exception after an unconfirmed undo; new `CanRetry` | Undo per entry |
| `src/Tsundoku.Client/Features/Scan/ScanReceiptList.razor(.cs)` | "Try again" and its text follow `CanRetry` | |
| `docs/concept.md` 7.1, 8.4, 10; `docs/architecture.md` "Scan modes" | The rule, without an exception | |
| `tests/Tsundoku.Client.Tests/Features/Sync/CollectionServerStub.cs` | `Time`: when the server applies commands, so receipts can have different times | |
| `tests/Tsundoku.Client.Tests/Features/Scan/ScanPageTests.cs` | See *Tests* | |

### Deviations from the plan

- **"Try again" of an unconfirmed undo** is no longer offered once the store shows another receipt (not in the plan, not in the review). If the server had not stored the undo, the repetition would revert this receipt, which is the same damage as #3. The entry then shows the existing text "The change could not be saved." without a button, because the other text asks the user to try again. Scanning the book again settles the entry. The lead should confirm this, because the user sees it.
- **Previous status after an unconfirmed undo:** the plan always takes over the status before the first scan. This is now only done if the own receipt is still there or only the first of two undo commands was stored. Otherwise the status the store shows is restored. Before, a status set elsewhere in the meantime was replaced by the older one.

### Tests

Before the fix, 14 of 84 cases of `ScanPageTests` failed:

| Test | Cases, failing before | Finding |
|---|---|---|
| `UndoIsNotOfferedAfterVolumeWasReceivedElsewhere` | 2, 2 | #3 |
| `UndoIsNotOfferedIfVolumeWasReceivedElsewhereAfterUnconfirmedUndo` | 6, 6 | #4 |
| `RescanAfterUnconfirmedUndoReceivesVolume` | 7, 3 | #4 |
| `UnansweredUndoIsNotRepeatedAfterVolumeWasReceivedElsewhere` | 2, 2 | found while checking the paths |
| `UndoRestoresStatusChangedElsewhereAfterUnconfirmedUndo` | 1, 1 | found while checking the paths |
| `UndoIsOfferedAfterOtherValueWasChangedElsewhere`, `UndoIsOfferedAfterFailedPull` | 3, 0 | guard against withholding too much |

Written together with the fix: `UndoIsNotOfferedIfScanDuringLostUndoMeetsOtherReceipt` (path 6 below). It was not run against the old code; it fails if `Applied` alone counts as proof.

Changed expectation, as decided: in `RescanAfterUnconfirmedUndoReceivesVolume`, the three cases with a stored undo and a failing pull expect no undo. That the volume ends up received stays asserted in all cases. A case without a stored undo and with a failing pull was added. No other expectation was changed.

In a copy, each part of the rule was removed from `ScanSession` in turn (10 variants); every variant makes at least one test fail.

### Repairs

| # | Result |
|---|---|
| 3 | `fixed`. The receipt is identified by `ReceivedAt`, which is taken over while the store shows exactly the version that results from the receipt. So the time of the client is replaced by the one of the server with the next pull. If that version was never seen, or `ReceivedAt` differs, the undo is not offered |
| 4 | `fixed`. `IsOwn` is no longer set before the answer. Every scan needs its own `Applied`, and the store has to show the resulting version |

### All paths on which an undo is offered

"Own" means that the store shows the receipt made by scanning. "Elsewhere" is another device or another page of this client. Paths marked "code" were traced in the code only; the others have a test.

| # | Path | Undo offered | Checked by |
|---|---|---|---|
| 1 | Scan, `Applied` | yes | `ScanningOrderedVolumeReceivesIt`; with a failing pull `UndoIsOfferedAfterFailedPull` |
| 1a | then another value changed elsewhere | yes | `UndoIsOfferedAfterOtherValueWasChangedElsewhere` |
| 1b | then set back elsewhere, pulled | no | `UndoIsNotOfferedAfterVolumeChangedElsewhere` |
| 1c | then set back and received elsewhere, pulled | no | `UndoIsNotOfferedAfterVolumeWasReceivedElsewhere` |
| 1d | as 1c, not pulled | yes, accepted in `00-lead.md` | code |
| 2 | Scan, `Conflict` | no | `UndoIsNotOfferedIfVolumeWasChangedBeforeScan` |
| 3 | Scan, rejected | no | `RejectedReceiptIsReported` |
| 4 | Scan, no answer | no, "Try again" | `UnansweredReceiptIsReported` |
| 4a | "Try again", `Applied` | yes | `UnansweredReceiptIsRepeatedWithSameCommand` |
| 4b | "Try again", `Duplicate` or `Conflict` | no | the same test, `UndoIsNotOfferedIfUnconfirmedReceiptMayBeFromElsewhere` |
| 4c | "Try again", rejected or no answer | no | code |
| 4d | Another scan; store not received, `Applied` | yes, restores the shown status | `UndoRestoresStatusLearnedAfterUnconfirmedReceipt` |
| 4e | Another scan; store already received, or `Conflict` | no | `UndoIsNotOfferedIfUnconfirmedReceiptMayBeFromElsewhere` |
| 5 | Scan of a received volume without an unconfirmed change | the entry is unchanged, nothing is sent | `ReceivedVolumeShowsNoticeAndSendsNothing`, `RescanDuringReceiptIsNotSentTwice` |
| 6 | Scan while the undo runs; undo stored, `Applied` | yes | `ScanDuringUndoKeepsNewReceipt` asserts the entry; the button: code |
| 6a | as 6, undo not or partly stored | no | `UndoIsNotOfferedIfScanDuringLostUndoMeetsOtherReceipt`; partly stored gives `Conflict`: code |
| 7 | Undo, `Applied`, `Conflict` or `Duplicate` | the entry is removed | `UndoRestoresVolumeAndOrderItem`, `UnansweredUndoIsRepeatedWithSameCommands`; `Conflict`: `UndoIsOfferedAfterFailedPull` |
| 8 | Undo, rejected | no | `RejectedUndoIsReported` |
| 9 | Undo, no answer; store shows the own receipt or a volume not received | "Try again" | `UnansweredUndoIsRepeatedWithSameCommands` |
| 9a | as 9, store shows another receipt | no, no "Try again" | `UnansweredUndoIsNotRepeatedAfterVolumeWasReceivedElsewhere` |
| 10 | Scan after 9; store shows the own receipt, `Applied` | yes, restores the earlier status | `RescanAfterUnconfirmedUndoReceivesVolume`, 0 stored commands |
| 10a | as 10, `Conflict` | no | the same test with stored commands and a failing pull; `UndoIsNotOfferedIfVolumeWasReceivedElsewhereAfterUnconfirmedUndo` |
| 10b | Scan after 9; store not received, `Applied` | yes | the same test with a successful pull; `UndoRestoresStatusChangedElsewhereAfterUnconfirmedUndo` |
| 10c | Scan after 9; store shows another receipt | no, whatever the answer is | `UndoIsNotOfferedIfVolumeWasReceivedElsewhereAfterUnconfirmedUndo` |
| 10d | Scan after 9, no answer | no, continues like 4; the next scan takes the status the store shows | code |

What remains:

- **Undo missing although the receipt is the own one** (harmless): the store never showed the version of the receipt, because the volume was changed between the receipt and the first successful pull.
- **Status overwritten, no receipt reverted:** "Try again" of an undo after the volume was set to another status elsewhere. Last write wins.
- **Wrong undo still possible in one theoretical case:** path 6 with a previous status other than `Ordered`, the undo lost without being stored, the volume set back and received elsewhere before the scan reaches the server, and a third change elsewhere before the pull that directly follows. Found in the code, not reproduced.

### Follow-up candidates

_None._

## #36

### Changes

_None._

### Deviations from the plan

_None._

### Tests

_None._

### Repairs

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 563 files need formatting
- `dotnet build -c Release`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 1169 passed, server 350 passed, 0 failed
- Repeated runs of this build with `/tmp/claude-0/s/046496255150/scratchpad/repair-runs/loop.sh`, on 4 cores:

  | Tests | Runs | At the same time | Failed runs |
  |---|---|---|---|
  | Whole client suite (1169) | 50 | 1 | 0 |
  | Whole client suite (1169) | 60 | 6 | 0 |
  | `ScanPageTests` (85) | 200 | 8 | 0 |

- Not run: all tests with `Category=Integration`, because Docker is not available. CI has to run them.

### Layout check in Chromium

No style and no text was added. The state of path 9a looks like a rejected change, which the check already covers; it was not added as a state of its own. The unchanged scripts ran again against this code from `/tmp/claude-0/s/046496255150/scratchpad/layout-round2`, at 390 x 844, 1280 x 800 and 320 x 640 in `en` and `de`: `NO PROBLEMS`. The screenshots were not looked at again.
