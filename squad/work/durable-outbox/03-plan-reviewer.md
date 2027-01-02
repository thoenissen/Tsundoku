Role: plan-reviewer
Commit: f6b4c77df72369fe20fa19f0c674f1cc4d3d29ee
Verdict: #39: revise; #75: revise

First plan review of the run. It covers `02-planner.md`. Finding numbers run across both issues.

## #39

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | *Scan*, `VolumeAssigner`; first follow-up candidate | "The existing limit stays" is not true. Today an unanswered assignment ends with the app: if the server never got it, the scan stays open and the user sees it after a restart. With the plan, the assignment is stored together with its `ResolveUnresolvedScan` and is always sent after a restart. The ISBN is then assigned and the scan resolved, but the volume is not received and nothing shows that. Concept 7.1 says that the assignment also receives the volume. A text that asks to keep the app open does not help when the phone ends it in the background. | `VolumeAssigner.AssignAsync` and `CreateAsync` add `CreateResolveCommands` to the commands of the assignment; `SendAsync` receives the volume only after the answer, in memory. Concept 7.1, last item. | Leave the scan open until the receipt is dispatched. `ScanSession.ReceiveAssigned` already calls `ResolveScans` after `SendReceipt`, so the resolve commands in the assignment seem unnecessary. After a restart the scan is then still listed, and concept 10 (`/scan`) already covers it: a volume that has the ISBN by now "is shown instead of the form and can be received". Add a test that restarts the app while the assignment waits. Adapt the follow-up candidate and `Scan.AssignmentWaiting`. |
| 2 | blocking | *Time of the action*; *Scan*, `VolumeAssigner` | The receipt after a waiting assignment gets the wrong time. It is dispatched only after `Completion`, possibly hours after the user confirmed, and the dispatcher stamps the time of the dispatch. That is the time of the upload, which the comment on #39 wants to avoid, and it contradicts concept 7.1 ("with the time of the confirmation"). "So no caller can forget it" hides this case. | `VolumeAssigner.SendAsync` calls `ReceiveAssigned` after the answer; `ScanSession.CreateReceipt` creates `MarkReceived(volume)` without a time. | Keep the time of the confirmation with the assignment and set it as `ReceivedAt` of this receipt. Extend the planned test of an assignment with a lost answer to assert the time after the clock was moved on. |
| 3 | blocking | *Approach*, `CommandDispatcher` and `SyncService.SendAsync` | The plan promises "saving precedes the request", but the command is added to the pending list before it is saved, and a running send loop takes "all unanswered commands, including the ones added while a request is running". It can therefore send a command whose save has not ended. This breaks the first scope item of #39 exactly for quick scans. `CommandIsStoredBeforeItIsSent` with a single dispatch does not notice it. | The two steps in *Approach*; issue #39: "Commands are persisted in IndexedDB before being dispatched". | Let the loop take only commands whose save has ended, successfully or not, and stop at the first other one to keep the order. Add a test with a second dispatch whose save is delayed while the first request is running. |
| 4 | note | `SyncService`, retry | If the commands are answered but the pull after them fails, nothing repeats the pull: the timer only runs while commands are *waiting*, and pull triggers are left to #40. After a conflict the device then shows its own state until the next change or start, although #39 asks for a refresh on conflict. A connection that has just returned is a likely moment for this. | `CollectionStore.Complete` only marks commands as acknowledged; only `ApplyChanges` removes them. | Let the same timer also run while acknowledged commands are left. It then only pulls. |
| 5 | note | *Layout*, `OutboxNotice` | The notice appears at any time above the page, and its button removes the refusals for good. A tap meant for a control below it can hit the button unread. | `ControlLock` exists for this case; `docs/architecture.md`, *Client data layer*. | Use `ControlLock` for the button, also when entries are added. |
| 6 | note | *Refusals* | The rule for fulfilled rejections does not match the server. `ResolveUnresolvedScan` also answers `Deleted` if the *volume* is deleted; the scan is then still open and the change was not fulfilled. Deleting or dismissing something already deleted is answered with `Applied`, not `Deleted`. | `UnresolvedScanCommandHandler.ResolveAsync` and `DismissAsync`; `VolumeCommandHandler.DeleteAsync`. | Derive the exception from the state after the pull (is the scan still open?), or drop it if no case is left. |
| 7 | note | *Notes*, another person signs in | The waiting changes of the first person are recorded as those of the second, and a read override is lost with a notice the wrong person sees. The concept prescribes sending the outbox after the sign-in, but does not regard a change of the user. | Concept 9, *Expired session*; `VolumeReadOverrideCommandHandler` rejects with `Invalid`. | Not part of this run. List it as a follow-up candidate, see below. |

### Previous findings

_N/A._

### Maintainer questions

_None._ Finding 1 needs none if the scan stays open. If the planner keeps the limit instead, the loss of the receipt has to be asked.

### Checked

- **Coverage:** every criterion and scope item of #39, its comment and the follow-up of #127 has a named test. Gaps: findings 1 to 4.
- **Premise:** read `SyncService`, `CommandDispatcher`, `CollectionStore`, `CommandProjection`, `LocalStore`, `local-store.js`, `SyncClient`, `CollectionPage`, `ScanSession`, `VolumeAssigner`, `UnresolvedScanQueue`, `UnresolvedScanOverview`, `SignOutForm`, `MainLayout`, `SyncEndpoints`, `SyncCommandExecutor` and the handlers of volumes and scans. Types and behavior exist as described, except for findings 1 and 6. The server has no limit for the number of commands and answers `400` before it executes any of them, so sending them one by one is safe. #38 is closed.
- **Idempotency:** searched `src` for uses of `CommandLogs`: only the executor uses it, and it never removes rows. A repeated command is therefore answered with `Duplicate`, however long it has waited.
- **Concept:** read 6, 7, 8.3 to 10 and M5. The changes the plan lists match its deviations; Q1 to Q3 agree with `00-lead.md`.
- **Conventions:** no migration, setting or variable is needed. `DataAccessConventionTests` already allows `LocalStore` in `SignOutForm` and `SyncService` in `MainLayout`; the plan needs no further exception. Resource keys are given in both languages.
- **Tests:** I searched for the existing tests and helpers the plan names; those I looked up exist. I did not run any test.
- **Simplicity:** extending the pending list of the store is the smallest way; a second list or service is avoided.
- **#128:** a later edit is sent after the stored assignment, so the plan's statement holds.

### Follow-up candidates

- **Waiting changes after another person signs in** (finding 7). After an expired session the local data stays on the device, and the startup sends the outbox as whoever signs in. `UpdatedBy` and the user of an unresolved scan are then wrong, and `SetVolumeReadOverride` is rejected. It fits #42, which handles the expired session.

## #75

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 8 | blocking | *Reporting*; criterion "The user is told that the cover was not accepted" | If the user leaves the page during the upload and the server refuses the image on the first attempt, nobody is told. The page reports answers of the first attempt, but only while it is shown; the refusal is stored only if the command was *waiting*. The concept explicitly allows leaving the page during the upload, and a large photo takes long enough for it. No named test covers the case. | `CollectionPage.SendAsync` returns without an outcome if the visit has ended; concept 10, `/volumes/{id}`: "also if the user leaves the page during the upload"; plan: "at once on the page if the user is still there" and "Otherwise the refusal is stored". | Store the refusal whenever no page has shown it, not only after an unanswered request. Add a test for the page of a volume and of a series: leave during the first upload, answer `415`, expect the notice. The same rule would serve every other change whose page was left. Also decide what happens if `PrepareAsync` refuses the file after the page was left. |
| 9 | note | *Sending* | While an upload fails temporarily, every later change waits behind it, and every new change starts the upload of up to 5 MB again. With a slow uplink the upload can hit the timeout each time, so scans stay unsent although the server can be reached. The reason given, the order of changes to the same volume, does not need this: commands for other entities never depend on a cover. | `SendAsync` stops at a cover whose upload `Failed`; "a new dispatch always tries at once". | Consider holding back only later commands of the same entity, or not repeating a failed upload before its delay has ended. If the plan stays as it is, name the effect under *Notes*. |

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- **Coverage:** criteria 1, 2 and 4 are met and have tests or a review; criterion 3 only in part (finding 8).
- **Premise:** `CoverEndpoints.UploadAsync` answers `201`, `204`, `400`, `409`, `413` and `415` as the plan assumes; `400` only occurs for an ID that is no UUID v7, which the client never sends. `SetVolumeCover` and `SetSeriesCover` are commands of their own (concept 6.2), so dropping the command loses no other change. The cover of `CreateSeries` is stored online before the command. #17 is closed.
- **Concept:** 6.2, 9 and 10 are on the list of changes; Q4 agrees with `00-lead.md`.
- **Conventions:** no migration; all new texts in both languages.
- **Tests:** apart from finding 8, the named tests would fail without the change.
- **Simplicity:** storing the image in the record of its command avoids a second store.

### Follow-up candidates

_None._

## Whole run

- The prompt contained no intended solution, suspected cause or hoped-for verdict.
- Node and Chromium are installed here, so the Chromium check of the plan can be run. `docker info` fails, as the plan says; the integration tests run in CI.
- The maintainer's request for the Chromium check is covered by scenarios 1 to 4 and the layout list. Scenario 3 could also include leaving the page during the upload (finding 8).
