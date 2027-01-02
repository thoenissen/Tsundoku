Role: plan-reviewer
Commit: 31ebf3b1b32079837ed3e784ccaf7cbc258012bb
Verdict: #39: approve; #75: revise

Review of revision 2 (`06-planner.md`). Finding numbers run across both issues and continue at 15. The one blocking finding, 15, needs a changed condition and a test, not another approach.

## #39

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 16 | note | *Layout*, `OutboxNotice`/`OutboxText` | The plan does not say how the notice names an entry that is deleted, which is what every `Deleted` refusal is about. With the existing queries the title is missing, so the notice would say "Change: ... the entry was deleted" and the user cannot tell which one. The answer to Q2 asks for title and reason. A refused `CreateVolume` or `CreateSeries` has no entity in the store either. | After the pull the entry is a tombstone. `CollectionStore.Find`, behind `FindVolume`, `FindSeries`, `FindEdition` and `FindOrder`, returns `null` for it. Tombstones do keep their values: `ChangeFeedService` maps deleted entities with the same `SyncDtoMapper.ToDto`. | Say that the title is also read from deleted entries (without a link), and from the command for an entry that was never created. Add both cases to `OutboxNoticeTests`; `Outbox.UnknownSubject` then remains for unreadable records. |
| 17 | note | *SyncService*, loading the outbox | The stored collection is shown before the stored outbox is loaded. In between, pages show the state without the waiting changes, and a change made then is not handled by the rules: a waiting cover that is restored after a removal is not dropped, because `AddPending` did not know it, and joins the order behind the removal. The window is short, and the lock of the buttons mostly covers it, but the images of waiting covers are loaded in it. | `LoadStoredCollectionAsync` calls `ApplyChanges`, which sets `IsLoaded` and raises `Changed`. The plan loads the outbox after it and puts restored commands "in front of ones dispatched meanwhile". | Load both, then put them into the store in one step. Pages can only dispatch once `IsLoaded` is set, so merging with commands dispatched meanwhile should no longer be needed. |

### Previous findings

- #1 to #7: closed, as in `05-plan-reviewer.md`; revision 2 changes none of their solutions.
- #11: closed. A command is only dropped after an empty request was answered with `200`. I checked in `SyncEndpoints.ExecuteCommandsAsync` and `SyncCommandExecutor.ExecuteAsync` that an empty list gives `200` and no results, and that `SyncClient` accepts such an answer. Both sides have a test.
- #12: closed. `ScanPage.razor` renders `IsbnAssignment` and `UnresolvedScanList` only in the mode Receive, and `ScanSession.SwitchMode` and `Open` raise `Changed` synchronously. `RejectionInCheckModeIsReported` covers all four changes.
- #13: closed. The due pull is a field of its own, set with every answer. `FailedPullAfterRejectionIsRepeated` would fail without it.

### Maintainer questions

_None._

### Checked

- **Coverage:** every criterion and scope item of #39, its comment and the follow-up of #127 has a named test. #38 is closed.
- **Premise:** read `SyncService`, `CommandDispatcher`, `SyncClient`, `CollectionStore`, `CommandProjection`, `LocalStore`, `local-store.js`, `CollectionPage`, `ScanSession`, `ScanPage`, `VolumeAssigner`, `UnresolvedScanQueue`, `UnresolvedScanOverview`, `IsbnAssignment`, `MainLayout`, `SignOutForm`, `ControlLock` and the server side of the commands. The plan describes them correctly.
- **New state "sent, pulled, but not answered":** the store can now apply a command on top of its own effect until the repetition is answered. I followed receipt, undo, cancelled item and created entities through `CommandProjection`: the values stay right, only the version is one too high. The server then logs a conflict, and no undo of somebody else's receipt is offered.
- **Time of the action:** `VolumeCommandHandler.ChangeStatusAsync` uses one value for receipt and delivery; the plan keeps that.
- **Concept:** compared 7.1, 8.4, 9 and 10 with the list of changes; Q1 to Q3 agree with `00-lead.md`.
- **Conventions:** no migration, setting, environment variable or dependency; all new keys in both languages.
- **Tests:** the existing tests the plan names and that I searched for exist. I did not run any test.
- **Simplicity:** one list, no new service.

### Follow-up candidates

_None_ besides the ones in the plan.

## #75

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 15 | blocking | *View* (Q4) together with *Covers that are no longer wanted* | The cover of the metadata lookup silently replaces a cover the user has chosen. While a chosen cover waits, the store shows the volume without a cover. If the user now assigns a scanned ISBN to this volume, the form offers the looked-up cover, and `VolumeAssigner` sends a `SetVolumeCover` for it. That is a "later cover command for the same volume", so the waiting cover is dropped without a notice, and the user's image is gone. The concept says that an existing volume only gets the looked-up cover if it has none (8.2, 8.4). This needs no long offline phase: a slow upload or its delay of up to 5 minutes is enough, because other changes no longer wait for it. Today the chosen cover wins, because its command is sent after the upload. No named test covers it. | `IsbnAssignment.razor.cs`: `OffersCover` requires `SelectedVolume is { CoverImageId: null }`. `VolumeAssigner.SendAsync`: dispatches `VolumeCommands.SetCover` if `FindVolume(...) is { CoverImageId: null }`. Its last argument to `ReceiveAssigned` (cover missing) uses the same condition. The plan does not mention these places. | Treat a volume with `HasWaitingCover` as one that has a cover, in all three places; the check in `SendAsync` has to be made when the answer arrives, because the cover can be chosen meanwhile. Add a test: with a waiting cover the form does not offer the looked-up one, and a cover chosen while the assignment runs is the one the server ends with. Name it in the concept change of 8.4. |
| 18 | note | *Sending*, `Failed` | The plan does not say what happens to the other waiting images when one fails. Uploads run one at a time; if the same image is always tried first and always fails (a `500`, or a timeout because of its size), no other cover is ever uploaded. | "one at a time", "`Failed`: a second timer ... repeats the upload". The tests only have one failing image. | Say that the next image is tried after a failure, and that the timer starts a round over all waiting images. Nothing depends on their order. Add a second image to the test of the failing upload. |
| 19 | note | *CoverClient*, *Attaching the image* | The ID of the image has two sources. `PrepareAsync(IBrowserFile)` returns a `CoverUpload` with an `Id`, but `SubmitCoverAsync` gets the command, which already contains `CoverImageId`, before the preparation. The two must be equal, or the command ends with `CoverNotFound`. | `VolumeDetailPage.UploadCoverAsync` creates the ID today and passes it to the upload and the command. | Let the page create the ID and pass it to `PrepareAsync`, as it does now with `UploadAsync`. |

### Previous findings

- #8 and #9: closed, as in `05-plan-reviewer.md`.
- #10: closed. The image leaves the record after the upload, and `LocalStore.WriteInOrderAsync` keeps this write before the save of any later command. I went through a removal, a chosen cover, a cover from AniList and a deletion, each dispatched before and after the upload and each with a restart: the later change wins, except in the short window of finding 17. `UploadedCoverKeepsItsPlaceAfterRestart` covers these cases.
- #14: closed. `FailedUploadIsReported` exists in both classes with the cases the plan names, and its new assertions are stated. `CoverNotUploaded` has no other use in `src`.

### Maintainer questions

_None._ The concept already answers finding 15.

### Checked

- **Coverage:** all criteria have a test or a review. #17 is closed.
- **Premise:** `CoverEndpoints` and `CoverImageService`: the same image again gives `204`, other data under the ID `409`; `413` and `415` as the plan says. `SetVolumeCover` and `SetSeriesCover` carry nothing but the cover.
- **Effect of leaving the cover out of the projection:** searched every use of `CoverImageId` in the client. Besides showing the image, only the places in finding 15 and the buttons for removing or replacing a cover depend on it.
- **Concept:** 6.2, 9 and 10 are on the list of changes; Q4 agrees with `00-lead.md`. 8.2 and 8.4 are affected by finding 15.
- **Conventions:** no migration; all new texts in both languages.

### Follow-up candidates

_None._

## Whole run

- The prompt contained no intended solution, suspected cause or hoped-for verdict. The harness also passed on a message of the maintainer ("option A everywhere"); it matches the answers in `00-lead.md`.
- The Chromium scenarios cover the request of the maintainer, including findings 10, 11 and 13.
