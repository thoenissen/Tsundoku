Role: reviewer
Commit: 9f2f599843e0ca3cb8a4d3d9552f938de452709d
Verdict: #35: findings; #36: pass

## #35

### Scope

Head `9f2f599843e0ca3cb8a4d3d9552f938de452709d`, equal to the upstream branch, clean tree. Base `d578a4888226be0bfbc6673d95e8b85ccfac387a` (`origin/main`). Repair delta against `6ee025b198122fb4638e17ff4494d074e1b27912` and the code it reaches. The delta is what `08-implementer.md` describes; the repair did not grow beyond its findings.

### Findings

Both were reproduced with probe tests in a copy of the repository. They need changes on two devices between a scan and its undo, so they are rare, but each one silently takes back a receipt of somebody else.

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 3 | blocking | `src/Tsundoku.Client/Features/Scan/ScanSession.cs`, `CanUndo` | `CanUndo` checks that the volume is `Received`, not that it is still the same receipt. Input: volume 1 is ordered and scanned here (`Applied`); another device sets it back to `Ordered` and receives it again; here volume 2 is scanned, whose pull brings the new state into the store. The entry of volume 1 still offers "Undo". A tap sets the volume to `Ordered`, clears the `ReceivedAt` of the other receipt and reopens its order item, and the entry disappears like after a normal undo. This contradicts `docs/concept.md` 7.1 (the undo reopens the item "that this receipt delivered"). `00-lead.md` lists this as a follow-up candidate that only occurs if the client has not pulled since. **That condition is wrong:** it also occurs after a pull, when the store already shows the other receipt. It is a defect of code that is new in this run, not a pre-existing one | Keep the `ReceivedAt` of the own receipt, as stored by the server, and offer the undo only while the store shows the same value. Note that the value of the projection differs from the one of the server until the pull has succeeded. Needs a test with different times; the stub currently gives every receipt the same `ReceivedAt`. What remains is the case without a pull since: the client cannot know it there, and "last write wins" (`docs/concept.md`, "Conflicts") applies |
| 4 | blocking | `ScanSession.cs`, `Receive` (`isContinued`) and `SendAsync`; `docs/architecture.md`, "When an undo is offered" | A scan after an unconfirmed undo gets `IsOwn = true` before the server answers, and the answer `Conflict` does not change it. Input: scan (`Applied`); "Undo" is stored, but its answer is lost; another device receives the volume; the book is scanned here again. The server answers `Conflict` and changes nothing, yet "Undo" is offered and would revert the receipt of the other device. Reproduced with a successful and with a failing pull after the lost answer. This contradicts the new text in `docs/concept.md` 7.1, which offers the undo only if the server has confirmed the receipt "based on its current status" and not if an answer was lost, and the decision on #2 in `00-lead.md`. `docs/architecture.md` justifies the exception with the own undo explaining the conflict; after a successful pull the store already contains the own undo, so it does not explain it | After a successful pull a `Conflict` is foreign, so the undo must not be offered. With a failed pull the own undo and a foreign receipt cannot be told apart by the answer; an unchanged `ReceivedAt` (#3) proves that the undo was not stored. If the undo is withheld in the remaining doubtful case, the expectation of `RescanAfterUnconfirmedUndoReceivesVolume` changes for the cases with a stored undo and a failing pull; if it stays offered there, the concept has to name the exception. This is the lead's decision. `07-reviewer.md` #2 suggested the exception without regarding this case |

Checked without a finding:

- The rule of the repair apart from #3 and #4: `Applied`, `Conflict`, `Duplicate`, rejected and lost answers traced through `ScanSession`, `CommandDispatcher`, `SyncService`, `CommandProjection`, `SyncCommandExecutor` and `VolumeCommandHandler`. Own earlier changes cause no false `Conflict`, because the projection counts the version like the server.
- `CollectionServerStub`: the new `Conflict` follows `SyncCommandOutcome.Changed`.
- The changed expectation in `UnansweredReceiptIsRepeatedWithSameCommand` follows the decision in `00-lead.md`. No other assertion was changed or removed.
- Effect of the new tests, by changing `ScanSession` in a copy: `Conflict` accepted, `Duplicate` accepted, status check removed, continued without an own receipt, never continued, and `CanUndo` without `IsOwn` each made 2 to 10 tests of `ScanPageTests` fail.
- Conventions: no hard-coded text, no model change, no issue numbers or `TODO`.

### Previous findings

- #1: `closed`. The waiting now checks its condition on the dispatcher of the renderer, where an answer is processed in one piece. No failure in the repeated runs under *Checks run*.
- #2: `closed`. The reproduced case (received elsewhere before the scan) and the one with an outdated `NotOwned` no longer offer the undo and have tests that fail without the repair. #3 and #4 are other ways to the same damage.

### Follow-up candidates

_None._ The candidate of `08-implementer.md` is finding #3.

## #36

### Scope

As under #35. The repair changes no code of the mode Check, only the waiting in its tests.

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
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 1153 passed, server 350 passed, 0 failed
- Repeated runs of this build on 4 cores:

  | Tests | Runs | At the same time | Failed runs |
  |---|---|---|---|
  | Whole client suite (1153) | 50 | 1 | 0 |
  | Whole client suite (1153) | 60 | 6 | 0 |
  | `ScanPageTests` (69) | 120 | 8 | 0 |

  An earlier series of 120 runs of the whole suite is not counted. It used a copy of the binaries outside the repository, where the same 6 tests failed in every run because `RepositoryPaths` did not find `Tsundoku.slnx`. No other test failed in it.
- Not run: all tests with `Category=Integration`, because Docker is not available. CI has to run them, including the new `OrderCommandApiTests.UndoingReceiptOfWishlistVolumeReopensItem`.

### Layout check in Chromium

Own run with a fresh publish of the head and the scripts of the implementer, themes swapped (phone dark, desktop light), at 390 x 844, 1280 x 800, 320 x 640 and 768 x 1024, each in `en` and `de`: `NO PROBLEMS`, all four signals with their tones and vibrations. The screenshots of all 21 states were looked at for phone and desktop in both languages as the visible window, not as full pages: no cut or overlapping text, also for the entry without a button. Those at 320 and 768 were only checked by the script.

Not verified: a real camera, audible sound, vibration, and iOS.

The prompt first named the head SHA as the one not to review; the lead corrected this as a mistake. It carried no intended solution and no expected verdict.
