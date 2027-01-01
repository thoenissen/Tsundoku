Role: reviewer
Commit: 6ee025b198122fb4638e17ff4494d074e1b27912
Verdict: #35: findings; #36: pass

## #35

### Scope

Head `6ee025b198122fb4638e17ff4494d074e1b27912`, base `d578a4888226be0bfbc6673d95e8b85ccfac387a` (`origin/main`). Full review. The diff is what `06-implementer.md` describes.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `tests/Tsundoku.Client.Tests/Features/Scan/ScanPageTests.cs`, `WaitForAnswers` (line 1291) and `Unlock` (line 1300) | The new tests fail at random on the unchanged head: 4 of 50 runs of the client test suite and 2 of 60 runs of `ScanPageTests` alone. Seen: `UnansweredReceiptIsReported` (both cases, line 356: signal `Failed` missing), `UnansweredReceiptIsRepeatedWithSameCommand` and `RescanDuringRepetitionReceivesVolume` (timeout in `Unlock`, line 1306). `RejectedReceiptIsReported` failed once in a modified copy in which only the start of the feedback was not awaited. `WaitForAnswers` waits for `IsRunning == false`, but `ScanSession.SendAsync` sets this before `NotifyChanged` (rendering, start of the lock) and `ReceiptFailed`. Since `Task.Yield` the answer runs on another thread, so the test can continue in between: it asserts too early, or advances the clock before the last lock has started, which then never ends. The app itself is not affected, because the browser runs this code on one thread. CI would fail from time to time | Wait for the effect that is asserted, for example the signal or the rendered button, or make the answer complete on the dispatcher of the renderer. Wait until the lock has started before advancing the clock. Then repeat the suite at least 50 times |
| 2 | blocking | `src/Tsundoku.Client/Features/Scan/ScanSession.cs`, `SendAsync`, `CanUndo`, `Undo` | "Undo" can revert the receipt of somebody else. Input: the volume is ordered; another device receives it; this client has not pulled since (it only pulls at its start and after its own changes). Scanning the book shows "Marked as received" and adds an entry, although the server changes nothing and answers `Conflict`. "Undo" then sets the volume to `Ordered`, removes the `ReceivedAt` of the other receipt and reopens its order item. This contradicts the new sentence in `docs/concept.md` 7.1, which limits the undo to the previous status and to the item "that this receipt delivered". Reproduced with a probe test in a copy of the repository: apply `SetVolumeStatus` `Received` on the stub after rendering, scan, undo; the volume is `Ordered` instead of `Received`. The same staleness restores `NotOwned` if the volume was ordered elsewhere. No test covers a `Conflict`; `CollectionServerStub` never answers it | The answer `Conflict` shows that the status the undo would restore may be outdated. Possible: do not offer the undo for such a receipt, except when it replaced an unconfirmed entry, where the conflict can come from the own earlier change (`RescanAfterUnconfirmedUndoReceivesVolume` must stay valid). The status can still be changed on the page of the volume. Needs a test and a sentence in the concept |

Checked without a finding:

- Criteria: both criteria of the issue hold in the code and have a test, apart from the outdated store in #2. Every scope item is covered; the unknown ISBN ends as the maintainer decided.
- Plan: notes #11 to #13 are settled as described. The listed deviations are justified.
- Session: traced scan, rescan, undo, repetition and lost answers through `CommandDispatcher`, `SyncService`, `CollectionStore`, `CommandProjection` and `VolumeCommandHandler`.
- Security: no new endpoint; the module fits the Content Security Policy; no secrets.
- Conventions: writes only through `CommandDispatcher`, feature folders, all keys in `en` and `de`, no model change, no issue numbers or `TODO` in the source, no remains of `DashboardVolume` or `Scan.LastIsbn`.
- Concept and `docs/architecture.md` agree with the code, apart from #2.
- Effect of the tests, by changing the code in a copy: 11 changes (item not reopened; signal in Check; feedback not awaited; undo keeps the result; no lock; undo without checking the status; result without its receipt; switch keeps the result; previous status always from the store; feedback started after leaving; scanned edition not first) each made at least one matching test fail.

### Previous findings

_N/A._

### Follow-up candidates

_None._

## #36

### Scope

As under #35.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

Checked: both criteria hold (`CheckSendsNoRequest` asserts the result directly after the scan and that no request was made); the texts per status, the unknown ISBN with hint and link, and the missing volumes follow Q2 and Q4; nothing in Check creates a command. Note #14 is settled. `MissingVolumeList` as a component of its own is justified.

### Previous findings

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 563 files need formatting, exit code 0
- `dotnet build -c Release`: 0 warnings, 0 errors
- `dotnet test -c Release --filter "Category!=Integration"`: client 1142 passed, server 350 passed, 0 failed in this run; see #1 for the repetitions
- Not run: all tests with `Category=Integration`, because Docker is not available. This includes the new `OrderCommandApiTests.UndoingReceiptOfWishlistVolumeReopensItem`. CI has to run them.

### Layout check in Chromium

Own run in `/tmp/claude-0/s/046496255150/scratchpad/layout-review` with the scripts of the implementer, a fresh publish of the head, and the themes swapped (phone dark, desktop light). Widths: 390 x 844 and 1280 x 800, additionally 768 x 1024, each in `en` and `de`. Result: `NO PROBLEMS`; all four signals play their tones and vibrate.

Screenshots of all 19 states were looked at for phone and desktop in both languages: no cut or overlapping text, no horizontal scrolling, the outcome of a scan is visible without scrolling while the camera runs, the buttons of the list are below the entry on the phone and beside it on the desktop, and the dashboard looks right. The screenshots at 768 were only checked by the script.

Not verified: a real camera, audible sound, vibration, and iOS.

The prompt carried no intended solution and no expected verdict.
