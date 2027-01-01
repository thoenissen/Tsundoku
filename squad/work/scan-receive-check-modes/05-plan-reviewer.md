Role: plan-reviewer
Commit: 08e3cb5394243ca6b53e301eb8dbdd353b3d8eb1
Verdict: #35: approve; #36: approve

"Session rule n" means the numbered rules of `ScanSession` in `04-planner.md`, #35.

## #35

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 11 | note | Session rule 1, "`Unconfirmed` without a running request" | While "Try again" runs for a receipt, a scan gives the notice and sends nothing, although the entry is still unconfirmed. If the receipt was stored, its answer and pull were lost, and the volume was set back to `Ordered` elsewhere, the repetition is answered as `Duplicate`. The volume then stays `Ordered`, and the card says "Already received". Very rare: the scan has to fall into the repeated request. | `CollectionStore.AddPending` shows the repeated receipt as `Received`; `SyncCommandExecutor.ExecuteInTransactionAsync` returns `Duplicate` without calling the handler | Dropping the condition on the running request closes the gap and makes the rule shorter: an unconfirmed entry never leads to the notice. A new command after the repeated one is as safe as in the other cases. The first, not yet answered request of a scan has no problem and keeps giving the notice, so `RescanDuringReceiptIsNotSentTwice` stays valid. |
| 12 | note | Feedback, `OutcomeIsSignalled` | The test proves that .NET calls the module with different names, not that the module knows them. A name that differs between `ReceiveOutcome` and `scan-feedback.js` would be silent, because errors never reach the page. | The feedback part of the Chromium check only names the running `AudioContext` and the console | Check in Chromium that each of the four names plays its tone and calls `navigator.vibrate`. |
| 13 | note | Tests, resource keys | `ScanMode.Receive` and `ScanMode.Check` look like keys built from the enum. The existing tests do not find a missing key of this kind. | `SharedResourcesTests.KeysUsedInComponentsExist` checks the keys written in components; each enum whose name builds a key has its own test, such as `EveryOrderStateHasText` | If the key is built from the enum, add `EveryScanModeHasText`; with literal keys nothing is needed. |

### Previous findings

- #1: closed. A scan never repeats old commands; the two `RescanAfterUnconfirmed...` theories cover a stored, a partly stored and a lost undo and a receipt set back on the server. #11 is a narrow remainder and does not block.
- #2: closed. The card shows the problem of its receipt; asserted in `RejectedReceiptIsReported`, `UnansweredReceiptIsReported` and `RescanDuringReceiptIsNotSentTwice`.
- #3: closed. Rule 6 and `ScanDuringUndoKeepsNewReceipt`.
- #4: closed. The result is removed and a hint shown. Keeping the repeat pause is reasoned.
- #5: closed. `FailureDuringCheckIsShownWithoutSignal`.
- #6: closed. The scanner is rendered after the feedback has started; `ScannerIsShownAfterFeedbackHasStarted`.
- #7: closed. The three tests are named.
- #8: closed. One enum, and `DashboardVolume` is shared as `VolumeEntry`.
- #9: closed. `ButtonsNameTheirVolume`.

### Maintainer questions

_None._ The effects a user sees beyond Q1 to Q5 (result removed by a switch, the hint, the silent line in Check) are recorded in `00-lead.md` as named to the maintainer.

### Checked

- Coverage: read #35 (no comments) and `00-lead.md`. Every criterion and scope item has a named test. The unknown ISBN ends in a notice as answered in Q1; #37 is open and owns the flow.
- Premise: #24 and #34 are closed. Confirmed in the code: the client does not create `MarkVolumeReceivedCommand` yet; `DashboardVolume` has a free `Href`, child content and no reference in the tests; `OrderDraftItemEntry` has the naming pattern of the buttons; `ControlLock` takes a comparable state; `OrderFilter` is the pattern for a service kept until the reload; the `Permissions-Policy` restricts neither sound nor vibration.
- Session rules: traced scan, rescan, undo, "Try again" and lost answers, each with a successful and a failed pull, through `CommandDispatcher`, `SyncService`, `CollectionStore`, `CommandProjection` and `VolumeCommandHandler`. A new receipt for a received volume changes nothing on the server (`ReceivingAgainChangesNothing`). The status an undo restores survives a partly stored undo. `BaseVersion` + 1 matches the version after the first command. Only #11 remained.
- Concept: 7.1, 8.4, 9 and 10 read. The extension of 7.1 is the answer to Q5; the changes of 8.4 and 10 are listed.
- Conventions: feature folders, reads from the store, writes through `CommandDispatcher`, lock of the buttons, both languages, no setting, no environment variable, no inline style. No model change, so no migration.
- Tests: the named cases can be built with `CollectionServerStub`, `LoseAnswers`, `Fail`, `RespondAsync` and `FakeTimeProvider`. The cases of #1 would fail with the old rule. The tests named as pinning existing behavior are marked as such.
- Simplicity: no dependency, no server change, no duplicate component. #11 would shorten a rule.
- Open questions: no decision of the maintainer is taken silently.

### Follow-up candidates

_None._

## #36

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 14 | note | `CheckResultCard`, "finds the volume in the store on every rendering, so the card follows a later pull" | Rendering the page is not enough if the card only gets the ISBN as a parameter: Blazor does not render a child again whose parameters are unchanged strings. | `ScanPage` is the only named subscriber of `Store.Changed`; `CheckFollowsCollection` would fail | Let the card subscribe to the store itself, or let the page look up the volume and pass it. The named test catches a mistake. |

### Previous findings

- #10: closed. Goal, approach and concept say that the scanned volume is listed if it is missing; `ScannedMissingVolumeIsListed` and `MissingVolumesTests` cover it.

### Maintainer questions

_None._ Q2 and Q4 are met.

### Checked

- Coverage: read #36 (no comments). Every criterion and scope item has a named test; starting without a network belongs to M5, as the criterion says.
- Premise: #34 is closed. `VolumeTile`, `VolumeStatusIcon`, `CollectionCalendar.IsPreOrdered`, `.volume-grid` and the grouping in `SeriesOverview` exist as described.
- Concept: "missing" is `NotOwned` or `Wishlist` as in 7.1; the changed wording of 8.4 follows the answer to Q4.
- Conventions: read-only from the store, both languages, no setting, no model change.
- Tests: each fails without the change; the fixed date separates ordered from pre-ordered, and `CheckSendsNoRequest` proves the lookup without a request.
- Simplicity: reuses tile, entry and calendar; no unnecessary part found.
- Open questions: none taken silently.

### Follow-up candidates

_None._

## Whole run

- The four notes do not block; they can be settled during the implementation without a new revision of the plan.
- Nothing was built or run; this review is based on reading the code at the commit above.
- The prompt carried no intended solution and no expected verdict.
