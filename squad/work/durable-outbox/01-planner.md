Role: planner
Commit: bd4bd8b9555bf4249e8f22bb7b6f2bdb22e21788
Verdict: #39: open questions; #75: open questions

The plan is written for the recommended answer of every open question. Parts that depend on an answer are marked with (Q1) to (Q4). Work that serves both issues (the outbox itself) is planned under #39; #75 only adds what concerns covers.

## #39

### Goal

Every change is written to the device before it is sent and stays there until the server has answered. Without a connection the change stays visible, also after the app was closed, and is sent automatically and in order when the server can be reached again. The app bar shows how many changes are waiting. A receipt made offline gets the time of the scan, not of the upload. "It is not certain that everything was saved / Try again" disappears from all pages, because the app repeats the change itself; a page treats an unanswered change as done. A change the server refuses later is reported with a notice.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Five volumes scanned in airplane mode are applied on the server after reconnecting | Pending commands stay in `CollectionStore`; `SyncService` sends them in order when `ConnectivityService` reports a connection or the backoff ends | Client: `ScanPageTests.FiveOfflineScansAreSentWhenConnectionReturns`; integration: `ClientSynchronizationTests.OfflineReceiptsAreAppliedAfterReconnecting`; Chromium scenario 1 |
| Closing the app while offline does not lose pending commands | Object store `outbox` in IndexedDB, written before the request, restored before the first request | `OutboxTests.PendingCommandsSurviveRestart`, `OutboxTests.CommandIsStoredBeforeItIsSent`; Chromium scenario 1 (the only proof of the JavaScript module) |
| Code, comments and documentation are in English | Convention | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | See *Tests* | Final check of the reviewer, CI |
| All new UI texts exist in `en` and `de` | See *Localization and configuration* | `SharedResourcesTests` (existing) |
| Scope: retry with backoff | `SyncService` | `OutboxTests.FailedRequestIsRepeatedWithGrowingDelay`, `OutboxTests.NothingIsRepeatedWhileOffline` |
| Scope: per-command results; refresh on conflict | Results are processed per command, and every answered request is followed by a pull, which returns the entity as the server stores it (a conflicting command was applied and has raised its `ChangeSequence`; a deletion arrives as tombstone) | `OutboxTests.ConflictShowsStateOfServer`, `OutboxTests.DuplicateIsRemoved`, `OutboxTests.LateRejectionIsUndoneAndReported` |
| Scope: pending count visible | `OutboxStatus` in the app bar | `OutboxStatusTests`, `MainLayoutTests` |
| Comment: time of the action for `ReceivedAt` | `ReceivedAt` on `SetVolumeStatusCommand` and `MarkVolumeReceivedCommand`, stamped by `CommandDispatcher` | `CommandDispatcherTests.ReceiptCarriesTimeOfAction`; integration: `SyncCommandApiTests.ReceiptUsesTimeOfAction` |
| #127: replace the in-memory queue of unsent scans | `UnresolvedScanQueue` loses everything about unsent commands | `ScanPageAssignmentTests.OfflineScanSurvivesRestart` |

### Approach

**Shape.** `CollectionStore._pending` already is an ordered list of commands projected over the confirmed entities. It becomes the in-memory outbox; there is no second list. `LocalStore` persists it, `SyncService` sends it. No new service is needed, and a component still only uses `CollectionStore` and `CommandDispatcher`, so `DataAccessConventionTests` stays as it is.

**`Features/Sync` (client)**

- `PendingCommand`: add `Cover` (see #75), `IsWaiting` (a request with it was not answered, or it was restored from the device) and the completion of its result.
- `CommandDispatcher.DispatchAsync(commands, CoverUpload? cover = null)` returns a new `CommandSubmission` instead of a nullable list:
  - `Results`: one result per command, or `null` if the commands are still waiting when the first attempt has ended;
  - `Completion`: task with the results, which ends once all commands are answered and the pull after it has ended (never, if the app is closed before).

  Steps: stamp the time (below), `AddPending` synchronously (visible at once, as today), save to the device, ask `SyncService` to send. Saving precedes the request. A failed save does not stop it (see *storage failure*).
- `SyncService`:
  - Loads the stored collection and then the stored outbox before its first request. Restored commands are put in front of ones dispatched meanwhile; a command that is already pending is skipped by its `CommandId`.
  - `SendAsync` (used by the dispatcher) runs in the existing strict order of calls. It sends all unanswered commands, including the ones added while a request is running, as one request up to the next command whose cover still has to be uploaded, until nothing is left or a request is not answered. One pull follows if at least one command was answered. Without any answer there is no pull: the commands stay, so there is nothing to clear up.
  - A dispatch whose commands were already part of an unanswered request returns without another attempt. Otherwise five scans on a hanging connection would wait for five timeouts in a row.
  - `PullAsync()` sends first and then pulls in any case. `PullAsync(abandoned)` and `CollectionStore.Discard` for unanswered commands are removed: nothing is given up anymore.
  - Retry: while commands are waiting and `ConnectivityService.IsOnline`, one timer based on `TimeProvider` repeats sending after 5 s, doubled up to 5 minutes. An answer and a returning connection reset it; a returning connection sends at once. While offline no timer runs. A new dispatch always tries at once. The triggers for *pulling* (visibility, periodic, `online` without waiting commands) belong to #40 and are not added.
  - Every outcome without readable results counts as temporary, with one exception: `400` means that the server cannot read the body, for example a command stored by an older version of the app. The commands are then sent one by one, and the one refused alone is treated as `Rejected`/`Invalid` and always reported. Without this, one unreadable command would block the outbox forever. `SyncClient.SendAsync` therefore tells "malformed" from "no answer".
- `CollectionStore`: `Complete` removes rejected commands and marks the others as acknowledged, as today. Acknowledged ones leave the view *and* the device together with the pull that contains their effect. `ApplyChanges` returns their identifiers, and `SyncService` passes them to `LocalStore.SaveChangesAsync`, which removes them in the same IndexedDB transaction, also if it skips the changes because of another tab. If the app is closed in between, they are sent again and answered with `Duplicate`. New members for the pages: `WaitingCount` (commands without an answer), `IsSending(entityId)`/`IsWaiting(entityId)`, `Refusals`, `IsOutboxStored`. All of them raise `Changed`.
- `CommandProjection`: a receipt uses `command.ReceivedAt ?? dispatchedAt`.
- **Refusals**: a rejected command is reported by the page if the answer arrives with the first attempt, as today. If it was waiting, nobody may be looking anymore, so its record is turned into an `OutboxRefusal` (`CommandId`, command, `OutboxRefusalReason`). It stays on the device until the user closes the notice. Not reported is a rejection whose intent is already fulfilled: a delete command, `DismissUnresolvedScan` or `ResolveUnresolvedScan` answered with `Deleted`.

**Time of the action (shared and server).** `SetVolumeStatusCommand` and `MarkVolumeReceivedCommand` get `DateTimeOffset? ReceivedAt { get; init; }`, not required. The issue comment only names the first command, but scanning sends the second one, which has the same problem. `CommandDispatcher` stamps both with the time of the dispatch if they set `Received` and carry no time, so no caller can forget it (`with` keeps the `CommandId`). `VolumeCommandHandler.ChangeStatusAsync` uses it instead of the server time for `ReceivedAt` and `DeliveredAt`, converted to UTC like `ScannedAt`, and at most the current server time, so a device with a fast clock cannot create a receipt in the future. `SyncCommandValidator` rejects `default`. Without a value the server time applies, as now.

**Local store.** `wwwroot/js/local-store.js`: `databaseVersion` 2 and an object store `outbox` with an auto-incremented key `sequence`, because UUIDs v7 created in the same millisecond are not ordered, and a unique index on `commandId`. Record: `commandId`, `command`, `dispatchedAt`, `cover`, `refusal`. New functions: `loadOutbox`, `saveCommands`, `refuseCommands`, `removeCommands`; `saveChanges` gets the acknowledged identifiers; `clear` empties the store as well. `LocalStore` wraps them with a new class `StoredCommand`.

- The command is stored as a JSON string written through the base type `SyncCommand` with `JsonSerializerOptions.Web`. This keeps `$type`, and a record that cannot be read does not make the others unreadable. An unreadable record becomes a refusal, so it is neither lost silently nor does it block the others.
- From now on a stored command is a contract across versions: a new property of a command must be optional. This goes into `docs/architecture.md` and is guarded by a test with fixed JSON of every command type.
- *Storage failure* (no IndexedDB, quota): the command is still sent from memory. `IsOutboxStored` becomes `false` and the notice warns as long as commands are waiting.
- *Several tabs*: each tab sends what it has loaded or created itself. A command sent twice is answered with `Duplicate`. A command left behind by a closed tab is sent with the next start.

**Pages.** `SubmissionOutcome.Unanswered` becomes `Waiting`. `CollectionPage` no longer keeps unanswered commands: `RetryAsync` and `_unconfirmedCommands` go, and `CanSubmit` only depends on `IsBusy`. In `Waiting`, `SeriesDetailPage`, `VolumeDetailPage` and `OrderDetailPage` close the form as after a success and leave after a deletion; `CreateOrderPage` opens the order, which the store already shows. `AddSeriesPage` opens the series. The members `Unconfirmed` of the problem enums and the "Try again" buttons for it are removed. "Try again" for online-only requests (collection not loaded, AniList, lookup) stays.

**Scan (`Features/Scan`)**

- `ScanReceipt.IsWaiting` replaces `ScanReceiptProblem.Unconfirmed`. A waiting receipt or undo shows a text instead of a button. `ScanSession` awaits `Completion` and then applies the existing rules (`IsProvenOwn`, `IsCurrent`), so the undo is offered as soon as the late answer is `Applied`. `Retry`, `CanRetry` and the special cases for scans after an unconfirmed change in `CreateReceipt`/`CreateResult` are removed: the store shows waiting changes in their order, so its status is what the next command meets. Scanning a book again whose receipt is waiting is "Already received". A waiting receipt gives no failure signal; one that is rejected later does.
- `UnresolvedScanQueue` and its entry are replaced by `UnresolvedScanTracker` and `UnresolvedScanTrackerEntry`, which only hold running assignments and the reason of a failed dismissal, resolution, assignment or a rejected scan (the last one with its command, so "Try again" can create a new one). Removed: sending, repeating and waiting for unsent scans, and the subscription to `ConnectivityService`. The store already shows a scan whose command is pending (`CommandProjection`), also after a restart, so `UnresolvedScanOverview` derives `Sending`, `NotSent` and `Stored` from `IsSending`/`IsWaiting`. Dismissing or resolving a scan that is not sent yet just adds the next command.
- `VolumeAssigner`: an unanswered assignment stays "running" and awaits `Completion`; then the cover of an existing volume and the receipt follow as today. `UnresolvedScanState.Unconfirmed` becomes `AssignmentWaiting`. As long as it lasts, a scan of the ISBN changes nothing. `RetryAsync` and `WaitUntilSentAsync` are removed; the outbox keeps the order. The existing limit stays: if the app is closed in this state, the ISBN is assigned, but the volume is not received. The text asks to keep the app open.
- `ScanPage.GetControls` includes the state of every unresolved scan besides its ISBN, because the added text moves the buttons.

**Layout**

- `Features/Sync/OutboxStatus`: icon and number in the app bar while changes are waiting, with the full text as `title` and for screen readers. CSS fades it in after one second, so it does not flicker with every change made online. New `IconName.Waiting`.
- `Features/Sync/OutboxNotice` (Q2): box above the page that lists refusals with what was concerned (title of the volume or series with a link, shop of the order, ISBN) and why, each distinct text once, a limited height with scrolling, and a button that removes them (`CommandDispatcher.DismissRefusalsAsync`). It also shows the storage warning. `MainLayout` puts it and `UpdateNotice` into one fixed container, so that they do not cover each other. It moves no button of a page. `OutboxText` derives title and link from the command and the store.
- `SignOutForm` (Q1): if `WaitingCount > 0`, asks with the `confirm` dialog of the browser, which also works for the icon in the app bar, and only removes the data after the confirmation.

### Data and migrations

No database migration: the new values travel in commands and end in existing columns. IndexedDB: version 2 with the object store `outbox`; the existing upgrade handler creates missing stores and keeps the stored collection.

### Localization and configuration

No settings. Resource keys (proposed texts, `en` / `de`):

| Key | en | de |
|---|---|---|
| `Outbox.Waiting` | Changes waiting to be sent: {0} | Noch nicht gesendete Änderungen: {0} |
| `Outbox.StorageFailed` | These changes cannot be stored on this device. They are lost if the app is closed before they are sent. | Diese Änderungen können auf diesem Gerät nicht gespeichert werden. Sie gehen verloren, wenn die App geschlossen wird, bevor sie gesendet sind. |
| `Outbox.RefusedTitle` | Not everything was saved | Nicht alles wurde gespeichert |
| `Outbox.Dismiss` | Got it | Verstanden |
| `Outbox.Deleted` | The change was not saved because the entry was deleted in the meantime. | Die Änderung wurde nicht gespeichert, weil der Eintrag inzwischen gelöscht wurde. |
| `Outbox.Order` | Order at {0} | Bestellung bei {0} |
| `Outbox.UnknownSubject` | Change | Änderung |
| `Account.ConfirmSignOut` (Q1) | Changes that have not been sent yet: {0}. They are lost when you sign out. Sign out anyway? | Noch nicht gesendete Änderungen: {0}. Sie gehen beim Abmelden verloren. Trotzdem abmelden? |
| `Scan.ReceiptWaiting` | Not sent yet. The change is sent as soon as the server can be reached. | Noch nicht gesendet. Die Änderung wird gesendet, sobald der Server erreichbar ist. |
| `Scan.AssignmentWaiting` | The assignment has not been confirmed yet. Keep the app open: the volume is received as soon as the server has answered. | Die Zuordnung ist noch nicht bestätigt. Lass die App geöffnet: Der Band wird als erhalten markiert, sobald der Server geantwortet hat. |
| `Scan.NotSent` (changed) | The scan is stored on this device and is sent as soon as the server can be reached. | Der Scan ist auf diesem Gerät gespeichert und wird gesendet, sobald der Server erreichbar ist. |

Reused for refusals: `SeriesDetail.NotSaved`, `VolumeDetail.DuplicateIsbn`, `Scan.Isbn`. Removed with their last use: `SeriesDetail.Unconfirmed`, `AddSeries.CreateUnconfirmed`.

### Concept and documentation

- `docs/concept.md`
  - 7.1: `ReceivedAt` and `DeliveredAt` are the time of the action on the device, at most the time of the server. The rule about repeating an unconfirmed undo is replaced (Q3).
  - 8.4: scans and receipts are stored on the device and sent later, also after a restart. Remove "It is lost if the app is reloaded ..." and the sending again by hand.
  - 9: new item "Outbox" (stored before sending, order, backoff, processing of results, conflict followed by a pull, later refusals, several tabs, storage failure); *Local store*: signing out with waiting changes (Q1).
  - 10: text above the table about the number in the app bar and the notice; rows `/`, `/scan`, and wherever "sent again" or "not confirmed" is described.
- `docs/architecture.md`: *Client data layer* (path of a command, commands that depend on each other, `CollectionPage`, path of a pull, local store with the contract for stored commands), *Scan modes*, *Unresolved scans*, *Client*.

### Tests

New in `tests/Tsundoku.Client.Tests`; a test double `StorageJSRuntime` (`Infrastructure`) keeps the outbox records in memory and can be handed to a second set of services, which is how tests restart the app:

- `Features/Sync/OutboxTests`: stored before sent; survives a restart in the original order, also for commands created in the same millisecond; visible in the store after a restart without a connection; everything waiting is sent in one request when the connection returns; growing delay and its reset (`FakeTimeProvider`); no attempt by the timer while offline; duplicate removed; conflict shows the state of the server; late rejection is undone, reported and still reported after a restart, until dismissed; fulfilled deletions are not reported; an immediate rejection is not reported twice; an acknowledged command stays stored until a pull succeeds; `400` isolates one command and the others are applied; an unreadable record does not affect the others; a failed save still sends and warns; a lost answer is repeated with the same `CommandId`.
- `Features/Sync/OutboxStatusTests`, `OutboxNoticeTests`: number, texts, links, removal, storage warning; both cultures.
- `Features/Sync/LocalStoreTests`: `ModuleMatchesService` covers the new functions and the object store; nothing is saved after `ClearAsync`.
- `Features/Sync/SyncCommandSerializationTests.StoredCommandsStayReadable`: fixed JSON of every command type without the optional values.
- `Features/Sync/CommandDispatcherTests`, `CommandProjectionTests`, `SyncCommandValidatorTests`: time of the action.
- `Features/Scan/ScanPageTests`, `ScanPageAssignmentTests`: five offline scans with their times; undo offered after a late `Applied` and not after `Conflict` or `Duplicate`; second scan of a waiting receipt is "Already received"; offline scan of an unknown ISBN survives a restart, can be dismissed, and is listed on the dashboard; assignment with a lost answer is finished without user action.
- `Features/Account/SignOutFormTests` (Q1): asks only with waiting changes; nothing is removed after a refusal.
- `Layout/MainLayoutTests`: restored commands are sent after the start.

New in `tests/Tsundoku.Server.Tests` (integration, run in CI): `SyncCommandApiTests.ReceiptUsesTimeOfAction` for both commands, with an offset other than zero, with the same `DeliveredAt` of the order item, and limited to the server time; `ClientSynchronizationTests.OfflineReceiptsAreAppliedAfterReconnecting` with five volumes. `SyncTestClient` has to pass the new dependencies of `SyncService`.

Existing tests that assert the replaced behavior are rewritten to the new one and not dropped without a successor:

- `CommandDispatcherTests`: `UnreachableServerRollsBack`, `UnusableAnswerRollsBack`, `TimeoutRollsBack` now assert that the change stays and is sent again; `StoredCommandWithLostResponseStaysVisible`, `RepeatedFailedCommandKeepsCommandId` use the automatic repetition.
- `Unanswered...` tests of `SeriesDetailPageTests`, `VolumeDetailPageTests`, `OrderDetailPageTests`, `CreateOrderPageTests`, `AddSeriesPageTests`, and `DoubleTapOnTryAgainDoesNotAddVolume`: the page finishes, nothing is added twice.
- `ScanPageTests`: tests with `Unanswered`, `Unconfirmed`, `LostUndo` and `RescanDuringRepetition`; the undo must still never be offered for a receipt that may be somebody else's.
- `UnresolvedScanQueueTests` becomes `UnresolvedScanTrackerTests`; `ScanPageAssignmentTests.OfflineScanSaysThatItCanBeLost` asserts the new text.

### Out of scope

- Pull triggers on visibility, periodically and on `online` without waiting changes (#40); storage persistence and cached covers (#41); last synchronization, connectivity indicator, dashboard section and the notice for an expired session (#42). The existing redirect on `401` stays; because the outbox is stored, its commands are sent after the sign-in.
- Assigning an ISBN offline stays online-only, as the concept says.

### Open questions

**Q1: What happens when somebody signs out while changes are waiting?** Signing out removes all local data, which until now contained no unsent changes.
- A (recommended): the app asks first and names the number of changes. Signing out stays possible, for example on a borrowed device, and nothing is lost by accident.
- B: signing out is locked until everything is sent. Nothing can be lost, but if the server cannot process a change, the user cannot sign out.
- C: no question; the changes are lost.

**Q2: Where does the app tell that a change, or a cover (#75), was refused later?** The page where the change was made is usually closed by then.
- A (recommended): a notice above every page with the title and the reason, until it is closed, also after a restart. The number of waiting changes is shown in the app bar.
- B: only a section on the dashboard and a mark in the app bar. Less intrusive, but easily overlooked.

**Q3: May an undo of a scanned receipt that got no answer be sent again although the volume was received anew by somebody else in the meantime?** Section 7.1 currently forbids it for the repetition by hand, which no longer exists.
- A (recommended): the undo is sent like every other waiting change; last write wins (section 9). In the rare case that somebody has set the volume back and received it again meanwhile, this receipt is reverted and the conflict is logged. Section 7.1 is changed.
- B: the app drops a waiting undo as soon as it sees the other receipt. This keeps the rule, but a change made by the user disappears without having been sent, and the outbox needs an extra rule for it.

### Notes

- `Scan.NotStored` ("lost if the app is reloaded") stays for a scan the server rejects at once. This cannot happen with valid scans.
- If another person signs in after an expired session, the waiting commands are sent in their name; the commands carry no user except `SetVolumeReadOverride`, which the server then rejects and the notice reports. Binding the outbox to a user is not part of either issue.
- A server that answers a command permanently with `500` blocks the commands after it. They stay stored, and the delay limits the requests. Skipping it would change the order of dependent commands.
- While a request hangs, the page that started it stays locked until the timeout, as today. Scanning is not affected.
- #128 describes old values sent by "Try again". This button no longer exists, and a later edit is sent after the assignment and wins. The maintainer may want to close #128 after checking it.

### Revision

_N/A._

### Follow-up candidates

- A waiting assignment loses its receipt if the app is closed before the answer (ISBN assigned, volume not received). A receipt that the server only applies if the volume has the scanned ISBN, like `ResolveUnresolvedScan`, could be stored in the outbox together with the assignment.
- Let the user discard a single waiting change that the server can never process (`500`).

## #75

### Goal

A cover chosen offline is stored on the device and uploaded later. If the server refuses the image for good, the app does not try again, sends all other changes, keeps the previous cover, and tells the user which cover was not accepted and why.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A permanently refused upload is not retried and does not block other pending commands | `409`, `413` and `415` remove the command that assigns the cover, and sending continues with the next command | `OutboxCoverTests.RefusedCoverIsNotSentAgain` (theory over the three codes), `OutboxCoverTests.RefusedCoverDoesNotBlockOtherCommands`; Chromium scenario 3 |
| The other changes of the affected command are not lost | See *Approach*: the affected command contains nothing but the cover; all other commands, also of the same volume, are applied | `OutboxCoverTests.OtherChangesOfVolumeAreApplied` |
| The user is told that the cover was not accepted | `OutboxNotice` with title and reason (Q2); at once on the page if the user is still there | `OutboxNoticeTests.RefusedCoverNamesVolumeAndReason`, `VolumeDetailPageTests.RefusedCoverIsNotAssigned`, `SeriesDetailPageTests.RefusedCoverIsNotAssigned` |
| The concept describes the behavior | 6.2 and 9 | Review |
| English; format, warnings, tests; texts in `en` and `de` | As for #39 | As for #39 |

### Approach

- **`CoverClient`** is split: `PrepareAsync(IBrowserFile)` reads and scales down as today and returns a `CoverUpload` (`Id`, `ContentType`, `Data`) or `null` for a file that cannot be used; `UploadAsync(CoverUpload)` sends it. `CoverUploadStatus` becomes `Stored`, `TooLarge` (`413`), `Unsupported` (`415`), `Conflict` (`409`) and `Failed` (everything else, temporary).
- **Attaching the image**: `VolumeDetailPage` and `SeriesDetailPage` pass the prepared image with `SetVolumeCover`/`SetSeriesCover` to the dispatcher. `PrepareAndSubmitAsync` of `CollectionPage` takes commands with an optional image for this. The image is saved in the same record as its command. Covers from AniList and the metadata lookup stay online-only and keep their way.
- **Sending**: before a command with an image, `SyncService` uploads it. `Stored`: the image is dropped from memory and the command is sent. A permanent refusal: the command is removed from the store and answered locally with `Rejected`/`CoverNotFound`, which is what the server would answer. `Failed`: sending stops and the backoff applies, as for any other request; skipping the command would change the order of changes to the same volume.
- **Decision about the affected command**: it is dropped as a whole. The concept (6.2) gives the cover a command of its own, so it carries no other change; the previous cover stays. `CreateSeries` also has a `CoverImageId`, but its cover is stored online before the series is created and never goes through the outbox, so no code for removing a cover from it is added.
- **View** (Q4): until the image is uploaded, the store projects the command with the current cover, but with the raised version, so that later commands are based on the right one. Without this, `<img>` would request a cover the server does not have and not load it again after the upload. The pages show a hint (`CollectionStore.HasWaitingCover(entityId)`).
- **Reporting**: with the first attempt, the page shows `VolumeDetail.CoverRefused` as today. Otherwise the refusal is stored without the image, with the reason `CoverTooLarge`, `CoverUnsupported` or `CoverConflict`.
- The images of waiting covers are kept in memory as well. Each has at most 5 MB, and few are chosen offline, so loading them separately is not worth a second way.

### Data and migrations

_None_ on the server. The image is part of the `outbox` record of #39.

### Localization and configuration

| Key | en | de |
|---|---|---|
| `Outbox.Cover` | Cover of {0} | Cover von {0} |
| `Outbox.CoverTooLarge` | The cover was not accepted because the image is larger than {0} MB. Nothing else was lost; the previous cover is kept. | Das Cover wurde nicht angenommen, weil das Bild größer als {0} MB ist. Sonst ging nichts verloren; das bisherige Cover bleibt erhalten. |
| `Outbox.CoverUnsupported` | The cover was not accepted because the file is not a JPEG, PNG or WebP image. Nothing else was lost; the previous cover is kept. | Das Cover wurde nicht angenommen, weil die Datei kein JPEG-, PNG- oder WebP-Bild ist. Sonst ging nichts verloren; das bisherige Cover bleibt erhalten. |
| `Outbox.CoverConflict` | The cover could not be stored. Choose the image again. | Das Cover konnte nicht gespeichert werden. Wähle das Bild erneut aus. |
| `Outbox.CoverWaiting` (Q4) | The new cover is shown here as soon as it has been uploaded. | Das neue Cover wird hier angezeigt, sobald es hochgeladen ist. |

Removed with its last use: `VolumeDetail.CoverNotUploaded` and the problem members `CoverNotUploaded`.

### Concept and documentation

- `docs/concept.md` 6.2: after the paragraph about `PUT /api/covers/{id}`, which answers are permanent and what the client does then. 9, *Push*: the outbox stores the image with the command, uploads it first, repeats temporary failures, drops the assignment after a permanent refusal and reports it. 10: rows `/volumes/{id}` and `/series/{id}` (waiting cover).
- `docs/architecture.md`: *Covers* (upload) and *Client data layer*.

### Tests

- `Features/Sync/OutboxCoverTests` (new): upload precedes the command; image survives a restart; a temporary failure (`500`, timeout, no connection) is repeated with the same ID and keeps the order; `409`, `413`, `415` are final; commands before and after, also for the same volume, are applied; refusal is kept until dismissed, without the image; the store shows the previous cover until the upload, and the version of a following command fits.
- `Features/Covers/CoverClientTests`: adapted to the split and the new statuses.
- `VolumeDetailPageTests`, `SeriesDetailPageTests`: cover chosen offline shows the hint and is assigned later, also after leaving the page; `FailedCoverForOtherVolumeIsIgnored` and the cases of `RefusedCoverIsNotAssigned` with a temporary failure now expect the repetition.

### Out of scope

Showing stored covers offline (#41).

### Open questions

**Q4: What does the page show while a chosen cover is waiting for its upload?**
- A (recommended): the previous cover, or the empty frame, with a hint that the new one appears after the upload. Simple, and consistent with the other covers, which are not available offline before #41 either.
- B: the chosen image at once, in every place that shows covers. Nicer, but it needs an extra way to display images from the device in all of these places, which #41 may change again.

### Notes

- The server never deletes covers of series and volumes, so repeating an upload after a restart ends with `204` and not with a false `409`.
- A dropped cover command makes a later waiting command of the same volume a logged conflict, because its version is too high. It is applied all the same. Any rejected command already has this effect today.

### Revision

_N/A._

### Follow-up candidates

_None._

## Whole run

### Order of the implementation

1. Time of the action (shared, server, projection). 2. Local store and outbox in store, service and dispatcher with their tests. 3. Pages. 4. Scan. 5. Covers. 6. App bar, notice, sign-out. 7. Documentation. 8. Chromium check.

### Chromium check requested by the maintainer

The implementer runs it after the tests pass; the reviewer repeats it with the same script. The script is committed to `squad/work/durable-outbox/chromium/check.js`, which the lead removes with the folder before the pull request. Screenshots are written outside the repository.

- **Setup:** `dotnet publish src/Tsundoku.Client -c Release -o <temporary folder>`. A Node script serves `wwwroot` on `http://localhost:<port>` with `index.html` as fallback and with the headers of `SecurityHeadersMiddleware`, and answers `GET /api/account/me`, `GET /api/sync/changes`, `POST /api/sync/commands` and `PUT`/`GET /api/covers/{id}` from memory. The stub applies commands, remembers their `CommandId`, records time and order of all requests, and can refuse covers. The published build is required, because only its service worker starts the app offline. I checked this way with the current code: the app loads, `context.setOffline(true)` followed by `page.reload()` shows the stored collection, and `setOffline(false)` sets `navigator.onLine` again. Wait for `navigator.serviceWorker.ready` before going offline.
- **Scanner:** the camera is replaced in the published copy by a stub of `js/barcode-scanner.js` that reports an ISBN through `OnBarcodesRead`. The hash of the file in `service-worker-assets.js` has to be updated, otherwise the service worker is not installed.
- **Scenario 1 (#39):** go offline; scan five volumes and one unknown ISBN; change another volume on its page. The changes are visible and the number is correct. Reload while offline, then also close the page and open a new one in the same context: changes, number and unresolved scan are still there. Wait a few seconds, go online: without any user action the stub gets every command exactly once, in the original order, with `receivedAt` before the time of the connection; the number disappears and `outbox` in IndexedDB is empty.
- **Scenario 2:** the browser stays online, but the stub drops the connections. The changes wait, the delay grows, and they arrive after the stub answers again. An answer lost after applying leads to `Duplicate` and no second effect.
- **Scenario 3 (#75):** offline, choose a cover for two volumes and change the status of one of them; reload; online the stub refuses one image with `415`. It is uploaded once, the other cover and the status are applied, and the notice names volume and reason, also after another reload, until it is closed.
- **Scenario 4 (Q1):** signing out with waiting changes asks; declining keeps them.
- **Layout:** 390 x 844 and 1280 x 800, `en` and `de`. Full screenshots of `/`, `/scan` (waiting receipt, unresolved scan, rejected receipt), `/volumes/{id}` (waiting cover), `/series/{id}` and `/orders/{id}` after an unanswered change, each with a three-digit number in the app bar and a long user name, and the notice with one and with many entries, also together with the update notice. Look for: no horizontal scrolling (`scrollWidth <= clientWidth`), nothing cut off in the app bar, the notice covers neither the navigation nor its own button, no violation of the Content Security Policy and no error in the console except failed requests while offline.
- **Result in the implementer's handover:** command, browser version, one line per scenario and per width and language with the observed result, and the paths of the screenshots.

### Environment

- `docker info` fails here, so the tests run with `--filter "Category!=Integration"`. The integration tests named above run for the first time in CI.
- I read the issues and their comments through `gh api`. The prompt contained no intended solution or verdict.
