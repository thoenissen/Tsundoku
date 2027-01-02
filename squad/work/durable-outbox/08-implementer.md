Role: implementer
Commit: 9b668c20c48927c375cc5c20ced6a90b158a5493
Verdict: #39: done; #75: done

My prompt contained no intended solution, suspected cause or hoped-for verdict. The harness also passed on two messages of the maintainer ("option A everywhere", "ok"); they match `00-lead.md`.

## #39

### Changes
| File | What changed | Criterion |
|---|---|---|
| `Shared/.../SetVolumeStatusCommand.cs`, `MarkVolumeReceivedCommand.cs`, `SyncCommandValidator.cs`; `Server/.../VolumeCommandHandler.cs` | Optional `ReceivedAt`, used for receipt and delivery in UTC, at most the server time | Comment: time of the action |
| `Client/Features/Sync/SyncService.cs`, `RetryTimer.cs`, `SyncClient.cs`, `SyncCommandsAnswer.cs` | Sends only stored commands, in order; growing delay; due pull; isolation after `400` with the empty request | Applied after reconnecting; retry with backoff; results |
| `Client/Features/Sync/CollectionStore.cs`, `PendingCommand.cs`, `CommandDispatcher.cs`, `CommandSubmission.cs`, `CommandProjection.cs` | The pending commands are the outbox; refusals; stamp of the time; late results | Persisted before dispatch; results; time of the action |
| `Client/Features/Sync/LocalStore.cs`, `StoredCommand.cs`, `OutboxRefusal*.cs`, `wwwroot/js/local-store.js` | Object store `outbox`, database version 2 | Closing the app loses nothing |
| `CollectionPage`, the four pages based on it, `AddSeriesPage`, their `...Problem` enums | An unanswered change counts as done; "Try again" for it is removed | Retry |
| `Features/Scan` (`ScanSession`, `UnresolvedScanTracker` instead of `UnresolvedScanQueue`, `UnresolvedScanOverview`, `VolumeAssigner`, components) | No queue in memory; waiting receipts and assignments; receipt before resolution; time of the confirmation | Follow-up of #127 |
| `OutboxStatus`, `OutboxNotice`, `OutboxText`, `MainLayout`, `SignOutForm`, `app.css`, `Icon*`, `SharedResources*.resx` | Number in the app bar, notice, question before signing out, texts in both languages | Pending count visible; texts in `en` and `de` |
| `docs/concept.md` (6.2, 7.1, 8.2, 8.4, 9, 10), `docs/architecture.md` | As planned, including 8.2 and 8.4 for finding 15 | Documentation |

### Binding additions of `07-plan-reviewer.md`
| Finding | Implementation | Test |
|---|---|---|
| 16 | `CollectionStore.Find...OrDeleted` also returns tombstones. `OutboxText` reads names from them without a link, and from the refused creating command (also for series and edition above a volume) if the entry was never created. `Outbox.UnknownSubject` remains for unreadable records and entries nothing is known about | `OutboxNoticeTests.RefusalNamesEntry` (every kind, existing and deleted), `RefusalNamesEntryThatWasNeverCreated`, `UnreadableChangeIsReported` |
| 17 | `SyncService` loads collection and outbox and passes both to `CollectionStore.Restore` in one step, which raises `Changed` once. Merging by `CommandId` is kept for `AddSeriesPage`, which can dispatch before the collection is loaded | `OutboxTests.StoredDataIsShownInOneStep` (fails if the collection is shown first; checked by changing the code), `CommandDispatchedBeforeLoadFollowsStoredOnes` |

### Deviations from the plan
- I wrote the tests together with the code of each part and not strictly before it. To see them fail, I changed the code for findings 15, 17 and 18 and ran them; the named tests failed each time.
- The storage warning appears as soon as the first attempt of a change that could not be stored was not answered, not already during this attempt. Otherwise it would flash up with every change made online on a device without storage.
- On phones the page gets additional space at its end while the notice is shown, so that its last buttons can be scrolled out from under it.
- `OutboxTests` and `OutboxCoverTests` restart the app with `ClientInstance`, a second test context on a copy of the stored data.

### Tests
- New: `OutboxTests`, `OutboxStatusTests`, `OutboxNoticeTests`, `OutboxCultureTests` (`en` and `de`), and the tests named in the plan in `ScanPageTests`, `ScanPageAssignmentTests`, `CommandDispatcherTests`, `CommandProjectionTests`, `SyncCommandValidatorTests`, `SyncCommandSerializationTests`, `LocalStoreTests`, `SignOutFormTests`, `MainLayoutTests`. Integration: `SyncCommandApiTests.ReceiptUsesTimeOfAction`, `EmptyRequestIsAnswered`, `ClientSynchronizationTests.OfflineReceiptsAreAppliedAfterReconnecting`.
- Rewritten to the new behavior: the `Unanswered...`, `Unconfirmed...` and `...RollsBack` tests the plan lists. `UnresolvedScanQueueTests` became `UnresolvedScanTrackerTests`. Names changed with the meaning, for example `UnansweredUndoIsNotRepeatedAfterVolumeWasReceivedElsewhere` to `WaitingUndoIsSentAfterVolumeWasReceivedElsewhere`.
- Two tests of `ScanPageTests` were merged into others. `RescanDuringRepetitionReceivesVolume` is now a case of `RescanOfWaitingReceiptSendsNothing`. `UndoRestoresStatusLearnedAfterUnconfirmedReceipt` is now the case `isChangedElsewhere` of `WaitingReceiptIsSentAgain`: the late answer is a conflict, so the undo is not offered.
- `CollectionServerStub` limits the time of a receipt to its own like the server.

### Repairs
_N/A._

### Follow-up candidates
_None_ besides the ones in the plan.

## #75

### Changes
| File | What changed | Criterion |
|---|---|---|
| `Features/Covers/CoverClient.cs`, `CoverUpload.cs`, `CoverUploadStatus.cs` | Split into `PrepareAsync` and `UploadAsync`; `TooLarge`, `Unsupported`, `Conflict`, `Failed` | Permanent refusals distinguished |
| `SyncService.cs`, `CollectionStore.cs` | Uploads beside the order with their own delay; refusal drops only the cover command; unwanted covers are dropped; image removed after the upload | Not retried, blocks nothing, other changes kept |
| `CollectionPage.SubmitCoverAsync`, `VolumeDetailPage`, `SeriesDetailPage` | Previous cover with a hint; refusal on the page or in the notice | The user is told |
| `IsbnAssignment.razor.cs`, `VolumeAssigner.cs` | Finding 15 | Other changes kept |
| `docs/concept.md` 6.2, 8.2, 8.4, 9, 10 | Behavior described | The concept describes the behavior |

### Binding additions of `07-plan-reviewer.md`
| Finding | Implementation | Test |
|---|---|---|
| 15 | A volume with `HasWaitingCover` counts as one with a cover in `IsbnAssignment.OffersCover`, in the check before the looked-up cover is assigned (made when the answer arrives) and for "cover missing" (`VolumeAssigner.HasCover`). Named in 8.2 and 8.4 of the concept | `ScanPageAssignmentTests.WaitingCoverIsNotReplacedByLookup` (not offered), `CoverChosenDuringAssignmentIsKept` (chosen cover is the one the server ends with, no hint about a missing one). Each fails without its part; checked by changing the code |
| 18 | The timer starts a round over all waiting images, and the next one is tried after a failure. Any success starts again with the shortest delay | `OutboxCoverTests.FailedUploadIsRepeatedWithGrowingDelay` with a second image (fails if a round ends at a failure), `NewCoverIsTriedAtOnce` |
| 19 | The page creates the ID and passes it to the command and to `PrepareAsync(Guid, IBrowserFile)` | `VolumeDetailPageTests.UploadedCoverIsAssigned` and `SeriesDetailPageTests.UploadedCoverIsAssigned` compare the ID of the upload with the one of the command; `CoverClientTests` compares the ID of the prepared image |

### Deviations from the plan
- A cover the client gives up after an upload is answered locally with `Invalid`, not with `CoverNotFound`. The page has to tell it from the `CoverNotFound` of the server, for which the existing tests `RejectedChangeIsReported` and `RejectedCoverIsReported` expect "The change could not be saved."

### Tests
New: `OutboxCoverTests`; in both page classes `RefusalAfterLeavingPageIsReported`, `UnreadableCoverAfterLeavingPageIsReported`, `FailedUploadIsRepeated` (was `FailedUploadIsReported`); `VolumeDetailPageTests.HintAboutCoverLocksButtons`. Extended: `RefusedCoverIsNotAssigned`, `FailedCoverForOtherVolumeIsIgnored`. `CoverClientTests` is adapted.

### Repairs
_N/A._

### Follow-up candidates
- A volume without a cover offers no button to withdraw a chosen cover that waits for its upload, because "Remove cover" follows the shown cover. The user can only replace it, or remove it after the upload.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 669 file(s) need formatting.`
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`.
- `dotnet test -c Release --filter "Category!=Integration"`: client `Failed: 0, Passed: 1461`; server `Failed: 0, Passed: 493`. The client tests passed in six further runs in a row.
- Integration tests: Docker is not available. I ran all server tests once against a local PostgreSQL 16 (CI uses 19) with a temporary, uncommitted change of `PostgreSqlFixture`: 818 passed, including the three new ones. The 12 failures are `PostgreSqlContainerTests` (1) and `ContainerImageTests` (11), which need Docker itself. Neither server nor shared code has changed since. Their first regular run is CI.

### Chromium check
Command:

```shell
dotnet publish src/Tsundoku.Client -c Release -o <folder>
NODE_PATH=$(npm root -g) node squad/work/durable-outbox/chromium/check.js <folder>/wwwroot /tmp/claude-0/s/557773406260/scratchpad/chromium
```

Chromium 159.0.8154.112. Last complete run: 146 checks, all passed. Only comments and the formatting of tests have changed in the code since.

| Scenario | Observed |
|---|---|
| 1 | Five receipts, an unknown ISBN and a change on a volume page were shown offline with the number 7, also after a reload and after closing and opening the page. Online, the 7 commands arrived once, in the original order, with the times of the scans; number and `outbox` were empty afterwards |
| 2 | With dropped connections the changes waited; attempts of the timer followed after 5 s and then 10 s, and the changes arrived after the server answered again. The lost answer led to a duplicate without a second effect (version 2). A failed pull was repeated alone, also after a rejection with `Deleted`. With `400` for everything the number stayed at 1, nothing was reported, and the change arrived later |
| 3 | The image answered with `415` was uploaded once; the other cover (byte for byte) and the status were applied; the notice named volume and reason, also after a reload, until it was closed. After leaving the page during an upload, the receipt arrived first and the notice appeared on `/scan` with a locked button. The uploaded but unassigned cover was not uploaded again, its assignment arrived before the removal, and the volume had no cover |
| 4 | Signing out asked with the number 1; declining kept page and change; agreeing posted the form |
| 5 | After the reload the ISBN was assigned, the scan was still listed, and receiving there sent `MarkVolumeReceived` and then `ResolveUnresolvedScan` |

| Layout | Observed |
|---|---|
| Phone 390 x 844, `en` | No horizontal scrolling, app bar complete with a number above 100 and a shortened long name, notice covers neither the navigation nor its button, no console error, no violation of the Content Security Policy |
| Phone 390 x 844, `de` | The same |
| Desktop 1280 x 800, `en` | The same; the long name is shown completely |
| Desktop 1280 x 800, `de` | The same |

I looked at all pictures. One defect was found and repaired: on the German phone, the last button of the page stayed under the notices at the end of scrolling if many refusals and the update notice were shown together. The script checks this now.

The 36 screenshots are `/tmp/claude-0/s/557773406260/scratchpad/chromium/<phone|desktop>-<en|de>-<series|dashboard|volume|order|scan|notice-one|notice-many|notice-many-update|notice-end-of-page>.png`. In the full-page pictures, the fixed bars appear where the page was scrolled to.

Notes for repeating it:
- Chromium itself repeats a request on a dropped connection several times within a moment; the script counts such a burst as one attempt.
- Closing a page ends the emulated offline state a moment before the app, which then sends at once. The script therefore opens an empty page before it closes the app.
