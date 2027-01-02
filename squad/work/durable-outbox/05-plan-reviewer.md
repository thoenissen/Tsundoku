Role: plan-reviewer
Commit: eaf9cc8e18eabaeb9bafa169055e084dfaef8222
Verdict: #39: approve; #75: revise

Review of revision 1 (`04-planner.md`). Finding numbers run across both issues and continue at 10.

## #39

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 11 | note | *SyncService*, exception for `400` | A `400` does not only come from a body the server cannot read. If something else answers every request that way, sending one by one removes **every** waiting change, one after the other. #39 and concept 9 ask that the outbox is never lost; the notice lists the changes, but they are gone. | `AntiCsrfMiddleware` answers `400` too. The client always sends its header, so this one only matters behind a proxy that removes it. Reverse proxies and the host filtering of ASP.NET Core also answer `400`, for example for cookies that are too large. | Before a command is dropped, make sure that the endpoint works at all. `SyncEndpoints` answers an empty list of commands with `200`, so a request with an empty list would show it. Otherwise treat `400` as temporary. Add a test in which every request is answered with `400`: nothing is removed. |
| 12 | note | *Refusals*, "Who returns `true`" | `ScanPage` counts as having shown a refusal as soon as it is open. In the mode Check it shows neither the unresolved scans nor the form of an assignment, so a rejected assignment, dismissal or resolution is removed from the device unseen. It is lost if the app is closed before the user switches the mode. Receipts are not affected: Check has a hint for them. | `ScanPage.razor`: `IsbnAssignment` and `UnresolvedScanList` are only rendered for `ScanMode.Receive`; `HasReceiptProblem` exists for receipts only. | For `UnresolvedScanTracker` and `VolumeAssigner`, let the flag also require the mode Receive. |
| 13 | note | *SyncService*, retry (F4) | If every command of a request is rejected and the pull after it fails, nothing is acknowledged, so the timer does not repeat the pull. After `Deleted`, the device keeps showing the deleted entry, and every further change to it is rejected too. | `CollectionStore.Complete` only marks commands that were not rejected; the plan defines work as a waiting or an acknowledged command. | Remember that a pull is due after every answered request, instead of deriving it from acknowledged commands. |

### Previous findings

- #1: closed. The resolution leaves the request of the assignment. I checked that `ScanSession.ReceiveAssigned` resolves after the receipt and that `IsbnAssignment.razor` offers "receive" for a volume that has the ISBN. `RestartDuringAssignmentKeepsScan` covers both kinds of volumes.
- #2: closed. `ConfirmedAt` is set at the tap and used for `ReceivedAt`; the test moves the clock.
- #3: closed. `IsSaved` stops the loop, and `LocalStore.WriteInOrderAsync` keeps the saves in order as the plan says. The test delays the save of a second command.
- #4: closed. Finding 13 is a remaining case.
- #5: closed.
- #6: closed. The exception now matches `UnresolvedScanCommandHandler.ResolveAsync` and `DismissAsync`.
- #7: closed. Out of the run by decision of the lead and listed as follow-up candidate.

### Maintainer questions

_None._

### Checked

- **Coverage:** every criterion and scope item of #39, its comment and the follow-up of #127 has a named test.
- **Premise:** read `SyncService`, `CommandDispatcher`, `CollectionStore` (pending commands), `CommandProjection` (status), `LocalStore`, `local-store.js`, `SyncClient`, `CollectionPage`, `ScanSession`, `VolumeAssigner`, `UnresolvedScanQueue`, `UnresolvedScanOverview`, `IsbnAssignment`, `ScanPage`, `MainLayout`, `SignOutForm`, `ControlLock`, `ConnectivityService`, `SyncEndpoints`, `SyncCommandExecutor`, `VolumeCommandHandler` and `UnresolvedScanCommandHandler`. The plan describes them correctly, except for finding 11. #38 is closed.
- **Time of the action:** receipt and delivery use one value on the server and in the projection, so reopening the order item by this value keeps working.
- **Concept:** compared 7.1, 8.4, 9 and 10 with the list of changes; Q1 to Q3 agree with `00-lead.md`.
- **Conventions:** no migration, setting or environment variable; `DataAccessConventionTests` needs no further exception; all new keys are given in both languages.
- **Tests:** all existing tests I looked up by name exist. I did not run any test.
- **Simplicity:** the pending list of the store stays the only list; no new service or dependency.

### Follow-up candidates

_None_ besides the ones in the plan.

## #75

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 10 | blocking | *Sending* ("After a restart ... joins the order in the same way") and *Covers that are no longer wanted* | After a restart an older cover can win over a later choice. The rule that drops a cover only applies while its image is not uploaded, and only when the later command is dispatched. But the record keeps its image until the command is answered, so after a restart an uploaded cover counts as not uploaded again and joins the order *behind* the later commands. Example: cover A is uploaded, the connection is lost before its command is answered, the user removes the cover, and the app is closed. After the restart the removal is sent at once, then A is uploaded again and its command sent last: the removed cover is back for everybody. The same happens with a later cover from AniList, which needs no upload, and can happen with a second chosen cover if the repeated upload of A fails first. If the volume was deleted instead, the user gets the notice about a cover of a volume they deleted themselves. No named test covers it: the restart test has no later command, and the tests for replacing and deleting have no restart. | Plan: "With `Stored`, the image is dropped from **memory**", "The order on the device does not change. After a restart the image is uploaded again ... and the command joins the order in the same way". `VolumeCommandHandler.SetCoverAsync` applies a command whatever its base version is, so the last one wins. | Remove the image from the *record* as well once the upload has succeeded. The command is then an ordinary one after a restart and keeps its place before the later ones. Saves run in order, so a later command is never stored before this change. It also saves the second upload of up to 5 MB. Add a test that restarts between the upload and the answer, with a later removal, a later cover and a later deletion. |
| 14 | note | *Tests* | The cases with a temporary failure are in `FailedUploadIsReported` (volume and series), not in `RefusedCoverIsNotAssigned`. They assert the text of `VolumeDetail.CoverNotUploaded`, which the plan removes, and are not on the list of changed tests. | `VolumeDetailPageTests` line 1225, `SeriesDetailPageTests` line 2097. | Name them and say what they assert afterwards. |

### Previous findings

- #8: closed. A refusal is stored with the answer and only removed if the page has shown it; a file that cannot be used after the page was left is reported too. Both are tested for volume and series.
- #9: closed. Commands no longer wait for uploads, and uploads have a delay of their own. The reason for not holding back later commands of the same entity holds (an ISBN that moves from one volume to another). The new order causes finding 10.

### Maintainer questions

_None._

### Checked

- **Coverage:** all four criteria are met and have tests or a review.
- **Premise:** `CoverEndpoints` and `CoverImageService` answer as the plan assumes: the same image again gives `204`, and only `AniListLinkService` deletes images (avatars). `SetVolumeCover` and `SetSeriesCover` carry nothing but the cover. #17 is closed.
- **View:** leaving a waiting cover out of the projection keeps the base versions right within a session; after a restart a wrong base version only causes a logged conflict.
- **Concept:** 6.2, 9 and 10 are on the list of changes; Q4 agrees with `00-lead.md`.
- **Conventions:** no migration; all new texts in both languages.
- **Simplicity:** the second timer is justified by finding 9.

### Follow-up candidates

_None._

## Whole run

- The prompt contained no intended solution, suspected cause or hoped-for verdict.
- `docker info` fails here, as the plan says; the integration tests run in CI.
- The Chromium scenarios cover the request of the maintainer. Scenario 3 could also repeat the example of finding 10.
