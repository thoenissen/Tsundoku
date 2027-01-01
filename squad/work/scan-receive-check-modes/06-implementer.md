Role: implementer
Commit: 73d143f
Verdict: #35: done; #36: done

Implements `04-planner.md`. The prompt carried no intended solution and no expected verdict. Everything both issues share is listed under #35. Files without a folder are in `src/Tsundoku.Client/Features/Scan`.

## #35

### Changes

| File | What changed | Criterion |
|---|---|---|
| `ScanSession.cs`, `ScanReceipt.cs`, `ScanReceiptProblem.cs`, `ReceiveResult.cs`, `ReceiveOutcome.cs`, `ScanMode.cs` | Session with the rules of the plan | Receiving, notice, list with undo, continuous scanning |
| `ScanPage.razor(.cs)`, `ReceiveResultCard.razor(.cs)`, `ScanReceiptList.razor(.cs)` | Page with mode toggle, result, session list, lock | Mode toggle, cover display, unknown ISBN |
| `ScanFeedback.cs`, `wwwroot/js/scan-feedback.js` | Sound and vibration | Feedback |
| `Features/Sync/CollectionStore.cs`, `Features/Volumes/VolumeCommands.cs` | `FindVolumeByIsbn`; `MarkReceived`, `UndoReceipt` | Receiving, undo |
| `Features/Volumes/VolumeEntry.razor(.cs)`, `Features/Dashboard/DashboardPage.razor` | `DashboardVolume` moved and renamed | Cover display |
| `Program.cs`, `ClientTestContext.cs` | Registration of both services | |
| `wwwroot/css/app.css` | Toggle, result, list | |
| `SharedResources.resx`, `SharedResources.de.resx` | Keys of both issues as in the plan; `Scan.LastIsbn` removed | Texts in `en` and `de` |
| `docs/concept.md` 7.1, 8.4, 10; `docs/architecture.md` | As in the plan, for both issues | |

### Notes of the plan review

| # | Settled by |
|---|---|
| 11 | Adopted. An unconfirmed entry never leads to the notice, also while "Try again" runs. New test `RescanDuringRepetitionReceivesVolume`; it fails if the condition on the running request is put back |
| 12 | Chromium check: all four names play their tones with a running `AudioContext` and call `navigator.vibrate`. In addition the unit test `ScanFeedbackTests.EveryOutcomeHasSignal` compares the names of the enum with the module |
| 13 | The key is built from the enum, so `SharedResourcesTests.EveryScanModeHasText` was added |

### Deviations from the plan

- In the result card, the outcome is displayed above the title instead of below it (CSS `order`; the DOM order is unchanged). Below it, a long title pushed the outcome under the bottom navigation on the phone, which the plan rules out. Applies to both modes. In the session list the problem stays below the title.
- `SwitchMode` returns whether a result was removed; the hint is a state of the page, so it ends when the page is left.
- Additional tests: the ones named above and `UndoKeepsResultOfOtherVolume`; two more rows in `RescanAfterUnconfirmedUndoReceivesVolume` (previous status `Wishlist`: both commands stored, first command stored, each with a failing pull). Test helpers `RecordingModule` and `PendingImportHandler`.

### Tests

All tests of the plan exist under their names. `ScannedIsbnIsShown` was replaced as planned. `DashboardPageTests` passes unchanged.

Key rules were checked by changing `ScanSession` and running `ScanPageTests`:

- condition on the running request put back: `RescanDuringRepetitionReceivesVolume` fails
- previous status not taken over from an unconfirmed entry: 5 of 6 cases of `RescanAfterUnconfirmedUndoReceivesVolume` fail
- answer to an undo removes the entry of the volume instead of its own instance: `ScanDuringUndoKeepsNewReceipt` fails

In the tests, a lost or rejected answer arrives after the scan has been handled (`Task.Yield`), as it does in the browser. With a synchronous answer, `Failed` would be signalled before `Received`.

### Repairs

_N/A._

### Follow-up candidates

_None._

## #36

### Changes

| File | What changed | Criterion |
|---|---|---|
| `CheckResultCard.razor(.cs)` | Status, or unknown ISBN with hint and link | Result card, works without network, immediate |
| `MissingVolumes.cs`, `MissingVolumeList.razor(.cs)` | Missing volumes by edition | Missing volumes of a known series |
| `ScanPage.razor(.cs)` | Mode Check, line about problems in Receive | Never changes data |

### Notes of the plan review

| # | Settled by |
|---|---|
| 14 | The page looks up the volume on every rendering and passes it to the card. `CheckFollowsCollection` covers it |

### Deviations from the plan

- The list of missing volumes is a component of its own, `MissingVolumeList`, because it must be outside the `role="status"` region that contains the card.

### Tests

All tests of the plan exist under their names.

### Repairs

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --force -- src tests`: 0 of 563 files formatted in the last run
- `dotnet tool run reihitsu-format --check`: 0 of 563 files need formatting, exit code 0
- `dotnet build -c Release`: 0 warnings, 0 errors
- `dotnet test -c Release --filter "Category!=Integration"`: client 1142 passed, server 350 passed, 0 failed
- Not run: all tests with `Category=Integration`, because Docker is not available. This includes the new `OrderCommandApiTests.UndoingReceiptOfWishlistVolumeReopensItem`, which has only been compiled; CI has to run it.

### Layout check in Chromium

Files, all in `/tmp/claude-0/s/046496255150/scratchpad/layout-check`:

- `run.sh`: publishes the client and runs the check; repeat it with `bash /tmp/claude-0/s/046496255150/scratchpad/layout-check/run.sh` (about 2 minutes; prints `NO PROBLEMS` or a list)
- `server.js`: serves the published client with the Content Security Policy and Permissions Policy of `SecurityHeadersMiddleware` and a stubbed API (answers, rejects or drops commands)
- `camera.js`: replaces `getUserMedia` by a canvas that shows an EAN-13 code, so the real decoder reads it; records tones and vibrations
- `check.js`: the states and assertions
- `screenshots/`: `<view>-<language>-<number>-<state>.png`, with `-full` for the whole page

Covered: phone 390 x 844, desktop 1280 x 800 (dark theme) and additionally 320 x 640, each in `en` and `de`. States: dashboard; both modes before the camera starts; Receive with received, already received, unknown, not saved and unconfirmed; list with "Try again"; hint after the switch with the line about problems; Check with missing, wishlist, pre-ordered, ordered with a long title, owned with nothing missing, unknown, and a list of 52 missing volumes in two editions; list with two undo buttons; list after an undo and after returning from a volume.

Asserted: no horizontal scrolling; no cut text; no overlapping links or buttons; title and outcome visible without scrolling while the camera runs (390 and 1280 only); the scanner appears only after a feedback module delayed by 1.5 seconds; one `AudioContext`, running at every signal and closed after the page is left; tones and vibrations of all four signals; none of them in Check; no error in the console, apart from the phase in which the stub drops requests.

Found and fixed:

1. In the session list, the button overlapped the next entry when it was below the volume, because the link inherited `height: 100%`.
2. With a long title, the outcome was not visible on the phone; it is now above the title.
3. On the desktop, a long title reached below the window in German; the result is now as wide as the list (40rem).

Last run, after all fixes: `NO PROBLEMS`. The screenshots of the phone and the desktop were also looked at in both languages, those of 320 x 640 in German.

Limits: at 320 x 640 a long result needs scrolling while the camera runs. The camera, the vibration and the speaker are simulated or not audible here; sound and vibration on real devices, above all iOS, are not verified.
