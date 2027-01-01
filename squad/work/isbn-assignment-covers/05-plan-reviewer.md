Role: plan-reviewer
Commit: 0b818e2
Verdict: #37: approve; #123: approve

## #37

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 13 | note | Client: `ScanSession.Receive`, `VolumeAssigner` step 5 | The plan covers a rescan of the same book while its assignment is unanswered, but not while it is running. The store then already shows the volume with the ISBN, so `Receive` finds it and sends `MarkVolumeReceived`. If the assignment of an existing volume is rejected, the volume is received all the same, against "a rejected assignment never receives a volume". If it succeeds, `ReceiveAssigned` finds the volume received and says "The volume was already received", although this scan received it. The window is one request, so it is rare. | `CommandDispatcher.DispatchAsync` adds pending commands to the view before it sends them; `ScanSession.Receive` reads this view; `SyncService.SendAsync` runs requests in order, so the receipt is stored after the rejection | While the assignment of an ISBN is running, let a scan of it only show the running state. One test. |
| 14 | note | Client: table of states | Three states that the queue owns have no row, and so neither text nor actions: the assignment is running, the assignment was rejected, the dismissal failed. The texts `SeriesDetail.NotSaved` and `Scan.DismissFailed` are named elsewhere. A user who confirms and scans the next book sees a rejected assignment in the list only as "added to the unresolved scans". In view 2 the card above still says that no volume has the ISBN, while the view shows the volume that has it. | `04-planner.md`: `UnresolvedScanQueue` owns "an assignment that is running, unanswered or rejected" and "a failed dismissal"; "one text for every place"; `ReceiveResultCard` shows `Scan.UnknownIsbn` whenever `Result.Volume` is null | Add the three rows, and let the card follow the view. |
| 15 | note | Proposal: edition | A publisher that contradicts the lookup does not prevent a preselection: matching publishers are only preferred, so the only German edition stays preselected with another publisher. Example: only the manga is recorded, and the novel with the same title from another publisher is scanned. Series, edition and volume are then preselected wrongly, which the rule "only what is unambiguous" should avoid. The type and the publisher in the select let the user notice it, so it does not block. | `04-planner.md`, "Edition"; the lookup has no type (`IsbnMetadataResponse`), but usually a publisher | Consider preselecting no edition if both publishers are known and do not match. The cost is one more tap for imprints with another name. |
| 16 | note | Proposal: series | "Candidates, best first" has no order within a rank. The test "`Frieren` is listed first" depends on it, because "nach", "Ende" and "Reise" can also be shared words of other series. | Rank 3: "at least one shared word of four or more letters" | Name the order, for example the number of shared words, then the title. Put a second series of rank 3 into the test. |
| 17 | note | Notes; Concept 8.4 | Unsent scans are also lost if the session has expired when the connection returns: the first request is answered with `401`, and the app is loaded again through the login. This is not in the text, the concept change or the notes. Receipts made by scanning have the same limit today, and the maintainer accepted the loss on a reload, so no new question arises. | `UnauthorizedRedirectHandler.SendAsync` navigates with `forceLoad`; concept 9, "Expired session while online" | Name it in the note and in the follow-up for #39. |

### Previous findings

- #1: closed. One state text for card, list and dashboard; `OfflineScanSaysThatItCanBeLost` tests it after a single scan.
- #2: closed. "Dismiss" and "Later" are offered for the open scan, also offline; `OpenScanIsDismissed`.
- #3: closed. `ReceiveAssigned` has the case, with text, button and no receipt; concept 7.1 is limited; `AssigningReceivedVolumeKeepsReceipt`.
- #4: closed. Only a single equal title preselects, rank 2 only lists, the type is always shown; tests for both cases. Finding 15 is a remaining refinement.
- #5: closed. `Receive` resolves open scans for both outcomes; `ScanOfKnownIsbnResolvesOpenScan`.
- #6: closed. `UnresolvedScanQueue` owns both states, and the order of the views is fixed.
- #7: closed. Evaluated once after the load, with a test.
- #8: closed. Named in the change of concept 10.
- #9: closed. Fixed value in whole seconds.

### Maintainer questions

_None._ The changes of concept 7.1 and 8.4 follow from the maintainer's answers and existing rules.

### Checked

- Coverage: both criteria and all four scope items have an approach and a named test. Nothing is dropped silently.
- Maintainer answers: all four are implemented as recorded in `00-lead.md`.
- Premise: #33 and #35 are closed. Read `ScanSession`, `ScanPage`, `ReceiveResultCard`, `BarcodeScanner`, `CommandDispatcher`, `SyncService`, `CollectionStore`, `CommandProjection`, `SyncCommandExecutor`, `SyncCommandValidator`, `VolumeCommandHandler`, `VolumeCommands`, `VolumeDetailPage`, `DashboardPage`, `ConnectivityService`, `TitleSearch`. The named types, keys and behavior exist.
- Order of commands: a created volume has version 1, so `SetVolumeCover` with base version 1 fits. Unanswered commands are removed from the view also if the pull fails, so dropping an unanswered assignment in `Receive` is safe; only the running case is open (finding 13).
- Concept: compared with 6.1, 6.2, 7.1, 8.2, 8.4, 9 and 10. Every deviation is among the concept changes.
- Conventions: feature folders, writing only through commands, `EntityBase`, migration with trigger, soft delete, no setting, both languages. No violation.
- Tests: the named tests assert their criteria and fail without the change. The recorded DNB answer contains "One piece", 26, "Carlsen Manga!". Database behavior has integration tests.
- Simplicity: the queue, overview and assigner are justified by the answers 1a and 3a and by assignments that outlive the page. No smaller design found.

### Follow-up candidates

_None_ beyond those of the plan.

## #123

### Findings

_None._

### Previous findings

- #10: closed. `ProviderWithoutResultIsSkipped` is named with the right expectation: both lookups now ask Open Library.
- #11: closed. Named as accepted risk and as follow-up candidate.
- #12: closed. The reason holds: the early return carries the rule for failures.

### Maintainer questions

_None._

### Checked

- Coverage: every criterion has a test; `LargerCoverReplacesSmallerOne` fails on the current code, which returns at the first cover.
- Premise: #119 and #120 are closed; `MetadataProviderChain.FindAsync` works as described.
- Failure rule: compared with every existing test of the chain. `FailureWhileLookingForCoverKeepsResult` and `FailureBeforeResultIsReportedDespiteLaterCover` stay valid. The tests of `MetadataLookupServiceTests` and `MetadataApiTests`, which need Docker, were read: none combines a cover of Google Books with an expectation about Open Library.
- Concept: 8.2 is the only section with the rule; both places are listed.
- Conventions: no migration, setting or text needed.

### Follow-up candidates

_None_ beyond the one of the plan.

## Whole run

- The prompt contained no intended solution or hoped-for verdict.
- Review by reading; nothing was built or run. Docker is not available.
- No file was changed except this handover.
