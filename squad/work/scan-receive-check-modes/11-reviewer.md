Role: reviewer
Commit: a651b6e0ad8db1faaf09db724c4027b6216afa08
Verdict: #35: pass; #36: pass

## #35

### Scope

Head `a651b6e0ad8db1faaf09db724c4027b6216afa08`, equal to the upstream branch, clean tree. Base `d578a4888226be0bfbc6673d95e8b85ccfac387a` (`origin/main`, unchanged). Repair delta against `9f2f599843e0ca3cb8a4d3d9552f938de452709d` and the code it reaches. The delta is what `10-implementer.md` describes. The repair grew by the two listed deviations ("Try again" of an undo, previous status after an unconfirmed undo); both were reviewed like the rest.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 5 | note | `src/Tsundoku.Client/Features/Scan/ScanSession.cs`, `CreateReceipt` | An undo can restore an outdated status in one more rare case. Input: volume ordered and received by scanning; "Undo" is tapped and the book is scanned again while the undo runs; the undo is lost without being stored; before the scan reaches the server, another device sets the volume to `NotOwned`, which is exactly one change. The server answers `Applied`, and a later "Undo" sets `Ordered` instead of `NotOwned`. No receipt of somebody else is reverted. It needs the same coincidences as the theoretical case accepted in `00-lead.md`, with less damage, and matches `docs/architecture.md` ("the status the store showed at the scan"). It is missing in the list *What remains* of `10-implementer.md` | None needed. Recorded so that the accepted remainder is complete |
| 6 | note | `src/Tsundoku.Client/Features/Scan/ScanReceipt.cs`, remarks of `ReceivedVersion` | The remark says `null` means that the store already showed the receipt of somebody else. It is also `null` if the store shows the scan's own receipt whose answer was lost | "a receipt that is not known to be the scan's own" |

Checked without a finding:

- The rule in `CanUndo`, `CanRetry`, `CreateReceipt`, `IsCurrent`, `IsProvenOwn` and `UpdateReceivedAt`, traced through `CommandDispatcher`, `SyncService`, `CollectionStore`, `CommandProjection`, `SyncCommandExecutor` and `VolumeCommandHandler`. The server and the projection keep `ReceivedAt` when `Received` is set again and count the version alike, so both identify a receipt.
- Random sequences in a copy of the repository: scan, undo, "Try again", changes elsewhere, pulls, lost answers with 0 to 2 stored commands, failing pulls, and a scan during an undo or a repetition. Whenever the store had the state of the server, it was compared who had made the current receipt. About 56,000 different sequences with 79,000 compared states, 27,000 of them with "Undo": never an undo or a repeated undo for a receipt of somebody else. The same test against `ScanSession` of `9f2f599` found 23 wrong undos and 10 wrong repetitions in 8,000 sequences, so it detects #3 and #4. The theoretical case accepted in `00-lead.md` was not hit, because the test makes at most one change elsewhere during a running request.
- Where the restored status differed from the one before the last receipt, the first of two undo commands had been stored (intended), or it was #5, also with the scan lost as well and then repeated by "Try again".
- A missing undo for an own receipt occurred only as documented: after `Conflict`, after `Duplicate`, or if the version of the receipt was never seen.
- Effect of the tests, by changing `ScanSession` in a copy: 10 changes (undo without the comparison of the receipt; `Applied` alone as proof; `Conflict` accepted; no comparison of `ReceivedAt`; time of the client kept; undo always repeatable; previous status always continued; partly stored undo ignored; version for the receipt of somebody else; a receipt that is not own continued) each made 1 to 8 tests of `ScanPageTests` fail; the unchanged copy passed.
- Changed expectations: only the three cases of `RescanAfterUnconfirmedUndoReceivesVolume` decided in `00-lead.md`. That the volume is received stays asserted. No test was removed or weakened.
- `docs/concept.md` 7.1, 8.4, 10 and `docs/architecture.md` agree with the code. No hard-coded text, no model change, no issue numbers or `TODO`.

### Previous findings

- #1: `closed` (since `09-reviewer.md`); no failure in the repeated runs below.
- #2: `closed` (since `09-reviewer.md`); still holds.
- #3: `closed`. After a pull that shows the other receipt, no undo is offered; `UndoIsNotOfferedAfterVolumeWasReceivedElsewhere` fails without the repair. What remains without a pull is accepted in `00-lead.md`.
- #4: `closed`. No exception is left; `UndoIsNotOfferedIfVolumeWasReceivedElsewhereAfterUnconfirmedUndo` and the changed cases prove it. Concept, architecture and code state the same rule.

### Follow-up candidates

_None._

## #36

### Scope

As under #35. The repair changes no code of the mode Check.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 563 files need formatting
- `dotnet build -c Release`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 1169 passed, server 350 passed, 0 failed
- Repeated runs of this build on 4 cores, partly while other builds and the layout check were running:

  | Tests | Runs | At the same time | Failed runs |
  |---|---|---|---|
  | Whole client suite (1169) | 50 | 1 | 0 |
  | Whole client suite (1169) | 60 | 6 | 0 |
  | `ScanPageTests` (85) | 150 | 8 | 0 |

- Not run: all tests with `Category=Integration`, because Docker is not available. CI has to run them, including the new `OrderCommandApiTests.UndoingReceiptOfWishlistVolumeReopensItem`.

### Layout check in Chromium

Own run with a fresh publish of the head and the scripts of the implementer, themes swapped (phone dark, desktop light), at 390 x 844, 1280 x 800, 320 x 640 and 768 x 1024, each in `en` and `de`. Four states were added: undo not confirmed with "Try again"; the same entry after a receipt elsewhere ("The change could not be saved.", no button); undo gone after a receipt elsewhere; the entry settled by another scan. Result: `NO PROBLEMS`, including the signals. A first run stopped in the added part of the script, which waited for a text that was already shown; the script was corrected, not the application.

Looked at for phone and desktop in both languages: the four added states and the five existing ones with the session list. No cut or overlapping text; buttons below the entry on the phone and beside it on the desktop; entries without a button use the whole width. The remaining states, and all at 320 and 768, were only checked by the script, because the repair does not touch them.

Not verified: a real camera, audible sound, vibration, and iOS.

The prompt carried no intended solution and no expected verdict.
