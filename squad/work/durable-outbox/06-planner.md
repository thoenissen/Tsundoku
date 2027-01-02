Role: planner
Commit: b1c117fc2e905695e14dc9330c89275a3565c426
Verdict: #39: plan ready; #75: plan ready

Revision 2. This plan replaces `04-planner.md` and is complete in itself. (Q1) to (Q4) mark the parts that follow an answer of the maintainer, recorded in `00-lead.md`; (F1) to (F9) mark the parts that changed because of a finding of `03-plan-reviewer.md`, (F10) to (F14) because of one of `05-plan-reviewer.md`. Work that serves both issues (the outbox itself) is planned under #39; #75 only adds what concerns covers.

## #39

### Goal

Every change is written to the device before it is sent and stays there until the server has answered. Without a connection the change stays visible, also after the app was closed, and is sent automatically and in order when the server can be reached again. The app bar shows how many changes are waiting. A receipt made offline gets the time of the scan, not of the upload. "It is not certain that everything was saved / Try again" disappears from all pages, because the app repeats the change itself; a page treats an unanswered change as done. A change the server refuses is reported on the page that made it, or with a notice if that page is no longer shown or the answer comes later.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Five volumes scanned in airplane mode are applied on the server after reconnecting | Pending commands stay in `CollectionStore`; `SyncService` sends them in order when `ConnectivityService` reports a connection or the backoff ends | Client: `ScanPageTests.FiveOfflineScansAreSentWhenConnectionReturns`; integration: `ClientSynchronizationTests.OfflineReceiptsAreAppliedAfterReconnecting`; Chromium scenario 1 |
| Closing the app while offline does not lose pending commands (F11: nor does a server or proxy that answers everything with `400`) | Object store `outbox` in IndexedDB, restored before the first request | `OutboxTests.PendingCommandsSurviveRestart`, `OutboxTests.NothingIsLostIfEveryRequestIsAnsweredWith400`; Chromium scenario 1 (the only proof of the JavaScript module) |
| Code, comments and documentation are in English | Convention | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | See *Tests* | Final check of the reviewer, CI |
| All new UI texts exist in `en` and `de` | See *Localization and configuration* | `SharedResourcesTests` (existing) |
| Scope: commands are persisted before being dispatched | `SyncService` only sends commands whose save has ended (F3) | `OutboxTests.CommandIsStoredBeforeItIsSent`, `OutboxTests.CommandAddedDuringRequestIsStoredBeforeItIsSent` |
| Scope: retry with backoff | `SyncService` | `OutboxTests.FailedRequestIsRepeatedWithGrowingDelay`, `OutboxTests.NothingIsRepeatedWhileOffline` |
| Scope: per-command results; refresh on conflict | Results are processed per command, and every answered request is followed by a pull, which is repeated until it succeeds (F4). It returns the entity as the server stores it (a conflicting command was applied and has raised its `ChangeSequence`; a deletion arrives as tombstone) | `OutboxTests.ConflictShowsStateOfServer`, `OutboxTests.FailedPullAfterAnswerIsRepeated`, `OutboxTests.FailedPullAfterRejectionIsRepeated` (F13), `OutboxTests.DuplicateIsRemoved`, `OutboxTests.LateRejectionIsUndoneAndReported` |
| Scope: pending count visible | `OutboxStatus` in the app bar | `OutboxStatusTests`, `MainLayoutTests` |
| Comment: time of the action for `ReceivedAt` | `ReceivedAt` on `SetVolumeStatusCommand` and `MarkVolumeReceivedCommand`, stamped by `CommandDispatcher`; after an assignment the time of the confirmation (F2) | `CommandDispatcherTests.ReceiptCarriesTimeOfAction`, `ScanPageAssignmentTests.WaitingAssignmentIsReceivedWithTimeOfConfirmation`; integration: `SyncCommandApiTests.ReceiptUsesTimeOfAction` |
| #127: replace the in-memory queue of unsent scans | `UnresolvedScanQueue` loses everything about unsent commands | `ScanPageAssignmentTests.OfflineScanSurvivesRestart` |

### Approach

**Shape.** `CollectionStore._pending` already is an ordered list of commands projected over the confirmed entities. It becomes the in-memory outbox; there is no second list. `LocalStore` persists it, `SyncService` sends it. No new service is needed, and a component still only uses `CollectionStore` and `CommandDispatcher`, so `DataAccessConventionTests` stays as it is.

**`Features/Sync` (client)**

- `PendingCommand`: add `Cover` (see #75), `IsSaved` (its save has ended, successfully or not; also set for restored commands), `IsWaiting` (a request with it was not answered, or it was restored from the device) and the completion of its result.
- `CommandDispatcher.DispatchAsync(commands, CoverUpload? cover = null, Func<IReadOnlyList<SyncCommandResult>, bool>? showResults = null)` returns a new `CommandSubmission` instead of a nullable list:
  - `Results`: one result per command, or `null` if the commands are still waiting when the first attempt has ended;
  - `Completion`: task with the results, which ends once all commands are answered and the pull after it has ended, successfully or not (never, if the app is closed before).
  - `showResults` is called with the answers of the first attempt, after the pull. It returns whether the caller has shown them to the user (see *Refusals*).

  Steps: stamp the time (below), `AddPending` synchronously (visible at once, as today), save to the device, set `IsSaved`, ask `SyncService` to send. A failed save does not stop it (see *storage failure*).
- `SyncService`:
  - Loads the stored collection and then the stored outbox before its first request. Restored commands are put in front of ones dispatched meanwhile; a command that is already pending is skipped by its `CommandId`.
  - `SendAsync` (used by the dispatcher) runs in the existing strict order of calls. It sends the unanswered commands as one request, including the ones added while a request is running, until nothing is left or a request is not answered. It takes them from the front and **stops at the first one that is not `IsSaved`** (F3); the dispatch of that command asks to send again after its save. `LocalStore` already writes strictly in the order of the calls, so a later command is never saved before an earlier one, and a dispatch always finds its own commands ready. Commands that wait for a cover image are left out (see #75).
  - **A pull is due after every answered request**, whatever the results are (F13). `SyncService` remembers this in a field of its own (`_isPullDue`), which is set with the answer and only cleared by a successful pull. It is not derived from acknowledged commands, because a request whose commands were all rejected leaves none, and after `Deleted` the device would go on showing the deleted entry. `SendAsync` ends with one pull if one is due. Without any answer none becomes due: the commands stay, so there is nothing to clear up. A refusal the client decides itself (a cover, an unreadable record) is no answer to a request and is reported without a pull.
  - A dispatch whose commands were already part of an unanswered request returns without another attempt. Otherwise five scans on a hanging connection would wait for five timeouts in a row.
  - `PullAsync()` sends first and then pulls in any case. `PullAsync(abandoned)` and `CollectionStore.Discard` for unanswered commands are removed: nothing is given up anymore.
  - Retry: while work is left and `ConnectivityService.IsOnline`, one timer based on `TimeProvider` repeats it after 5 s, doubled up to 5 minutes. Work is a waiting command, which is sent, or a pull that is due; if only the pull is left, only the pull is repeated (F4, F13). After a restart nothing has to be remembered, because every start pulls. A success and a returning connection reset the delay; a returning connection tries at once. While offline no timer runs. A new dispatch always tries at once. Other triggers for *pulling* (visibility, periodic, `online` without work left) belong to #40 and are not added.
  - Every outcome without readable results counts as temporary, with one exception: `400` can mean that the server cannot read the body, for example a command stored by an older version of the app. Without this exception, one unreadable command would block the outbox forever. But a proxy, the host filtering or `AntiCsrfMiddleware` can answer **every** request with `400`, and then nothing may be dropped (F11). So:
    1. A request with several commands answered with `400` is repeated with one command at a time, in order. Commands that are answered normally are processed as usual.
    2. If a command alone is answered with `400`, the client sends a request with an empty list. `SyncEndpoints` answers it with `200` and an empty list of results.
    3. Only if this answer arrives, the command is treated as `Rejected`/`Invalid` and always reported, and the next one follows. With any other outcome the `400` is temporary like every other failure: the command and all after it stay, and the timer repeats the request.

    The check is made for each command that would be dropped, not once per attempt, so it also holds if the problem starts in between. `SyncClient.SendAsync` therefore tells "malformed" from "no answer".
- `CollectionStore`: `Complete` removes rejected commands and marks the others as acknowledged, as today. Acknowledged ones leave the view *and* the device together with the pull that contains their effect. `ApplyChanges` returns their identifiers, and `SyncService` passes them to `LocalStore.SaveChangesAsync`, which removes them in the same IndexedDB transaction, also if it skips the changes because of another tab. If the app is closed in between, they are sent again and answered with `Duplicate`. New members for the pages: `WaitingCount` (commands without an answer), `IsSending(entityId)`/`IsWaiting(entityId)`, `Refusals`, `IsOutboxStored`. All of them raise `Changed`.
- `CommandProjection`: a receipt uses `command.ReceivedAt ?? dispatchedAt`.

**Refusals** (F6, F8). One rule for all changes: *a refusal is reported by the notice unless the page that made the change has shown it.*

- With the answer, the record of a rejected command is turned into an `OutboxRefusal` (`CommandId`, command, `OutboxRefusalReason`) on the device. A refusal therefore survives if the app is closed right afterwards.
- After the pull that follows, or at once if none is due, `showResults` is called if this was the first attempt. `true` removes the refusals again. In every other case (`false`, no callback, a later attempt, a restart) they appear in `CollectionStore.Refusals` and stay there and on the device until the user closes the notice. They do not appear before, so the notice does not flash up for something the page shows.
- Who returns `true`: `CollectionPage`, if the visit is still the same; `AddSeriesPage`, if it is not disposed; `ScanSession`, if `ScanPage` is open; `UnresolvedScanTracker` and `VolumeAssigner`, if `ScanPage` is open **in the mode Receive** (F12). In the mode Check the page renders neither `IsbnAssignment` nor `UnresolvedScanList`, so a rejected scan, assignment, dismissal or resolution is reported by the notice there. For receipts the page is enough, because Check shows `Scan.ReceiptProblem`. `ScanPage` maintains both values in `UnresolvedScanTracker`, which the other two already know: it sets them when it opens and synchronously with every `ScanSession.Changed` (switching the mode, opening a scan), and clears them when it is disposed. The lists on `/scan` keep the reason as today, also for something the notice has reported.
- One refusal is no loss: `ResolveUnresolvedScan` answered with `Deleted` if the *scan* was dismissed elsewhere. The server gives the same answer if the *volume* was deleted, and then the scan is still open. Every successful pull therefore removes the refusals of this kind whose scan is not open in the store; the others are reported. No exception is needed for deletions and dismissals, because the server answers them with `Applied` if the entity is already deleted.

**Time of the action (shared and server).** `SetVolumeStatusCommand` and `MarkVolumeReceivedCommand` get `DateTimeOffset? ReceivedAt { get; init; }`, not required. The issue comment only names the first command, but scanning sends the second one, which has the same problem. `CommandDispatcher` stamps both with the time of the dispatch if they set `Received` and carry no time (`with` keeps the `CommandId`). The only caller whose action is earlier than its dispatch is the receipt after an assignment; it sets the time itself (F2, see *Scan*). `VolumeCommandHandler.ChangeStatusAsync` uses it instead of the server time for `ReceivedAt` and `DeliveredAt`, converted to UTC like `ScannedAt`, and at most the current server time, so a device with a fast clock cannot create a receipt in the future. `SyncCommandValidator` rejects `default`. Without a value the server time applies, as now.

**Local store.** `wwwroot/js/local-store.js`: `databaseVersion` 2 and an object store `outbox` with an auto-incremented key `sequence`, because UUIDs v7 created in the same millisecond are not ordered, and a unique index on `commandId`. Record: `commandId`, `command`, `dispatchedAt`, `cover`, `refusal`. New functions: `loadOutbox`, `saveCommands` (also removes dropped covers, see #75), `dropCoverImage` (removes only the image from a record, see #75), `refuseCommands`, `removeCommands`; `saveChanges` gets the acknowledged identifiers; `clear` empties the store as well. `LocalStore` wraps them with a new class `StoredCommand`.

- The command is stored as a JSON string written through the base type `SyncCommand` with `JsonSerializerOptions.Web`. This keeps `$type`, and a record that cannot be read does not make the others unreadable. An unreadable record becomes a refusal, so it is neither lost silently nor does it block the others.
- From now on a stored command is a contract across versions: a new property of a command must be optional. This goes into `docs/architecture.md` and is guarded by a test with fixed JSON of every command type.
- *Storage failure* (no IndexedDB, quota, another tab with an older version): the command is still sent from memory. `IsOutboxStored` becomes `false` and the notice warns as long as commands are waiting.
- *Several tabs*: each tab sends what it has loaded or created itself. A command sent twice is answered with `Duplicate`. A command left behind by a closed tab is sent with the next start.

**Pages.** `SubmissionOutcome.Unanswered` becomes `Waiting`. `CollectionPage` no longer keeps unanswered commands: `RetryAsync` and `_unconfirmedCommands` go, and `CanSubmit` only depends on `IsBusy`. It shows `Answered` from the `showResults` callback. In `Waiting`, `SeriesDetailPage`, `VolumeDetailPage` and `OrderDetailPage` close the form as after a success and leave after a deletion; `CreateOrderPage` opens the order, which the store already shows. `AddSeriesPage` opens the series; its navigation already checks whether the page is still shown. The members `Unconfirmed` of the problem enums and the "Try again" buttons for it are removed. "Try again" for online-only requests (collection not loaded, AniList, lookup) stays.

**Scan (`Features/Scan`)**

- `ScanReceipt.IsWaiting` replaces `ScanReceiptProblem.Unconfirmed`. A waiting receipt or undo shows a text instead of a button. `ScanSession` awaits `Completion` and then applies the existing rules (`IsProvenOwn`, `IsCurrent`), so the undo is offered as soon as the late answer is `Applied`. A waiting undo is sent like every other waiting change, also if the store shows that somebody else has received the volume again meanwhile (Q3): last write wins, and the server logs the conflict. The rules for *offering* an undo are unchanged. `Retry`, `CanRetry` and the special cases for scans after an unconfirmed change in `CreateReceipt`/`CreateResult` are removed: the store shows waiting changes in their order, so its status is what the next command meets. Scanning a book again whose receipt is waiting is "Already received". A waiting receipt gives no failure signal; one that is rejected later does.
- `UnresolvedScanQueue` and its entry are replaced by `UnresolvedScanTracker` and `UnresolvedScanTrackerEntry`, which only hold running assignments and the reason of a failed dismissal, resolution, assignment or a rejected scan (the last one with its command, so "Try again" can create a new one). Removed: sending, repeating and waiting for unsent scans, and the subscription to `ConnectivityService`. The store already shows a scan whose command is pending (`CommandProjection`), also after a restart, so `UnresolvedScanOverview` derives `Sending`, `NotSent` and `Stored` from `IsSending`/`IsWaiting`. Dismissing or resolving a scan that is not sent yet just adds the next command.
- `VolumeAssigner`:
  - **The scan stays open until the receipt is dispatched** (F1). `AssignAsync` and `CreateAsync` no longer put the commands of `CreateResolveCommands` into the request of the assignment. `ScanSession.ReceiveAssigned` dispatches the receipt and then resolves the scans, which it already does today (`SendReceipt`, then `ResolveScans`; also if the volume was already received and there is no receipt). The receipt is stored before the resolution, so if the app is closed at any point, either the receipt is stored or the scan is still open.
  - An unanswered assignment stays "running" and awaits `Completion`; then the cover of an existing volume, the receipt and the resolution follow. `UnresolvedScanState.Unconfirmed` becomes `AssignmentWaiting`. As long as it lasts, a scan of the ISBN changes nothing. `RetryAsync` and `WaitUntilSentAsync` are removed; the outbox keeps the order.
  - After a restart the assignment is sent from the outbox, nobody waits for its answer, and the scan is still listed on `/scan` and the dashboard. Its entry shows the volume that has the ISBN with the existing button `IsbnAssignment.Receive`, and scanning the book again receives it as well. No new user interface is needed; concept 10 (`/scan`) already describes it.
  - **Time of the confirmation** (F2): `UnresolvedScanAssignment` gets `ConfirmedAt`, set by `BeginAssignment` at the tap, before the cover is stored. `ScanSession.ReceiveAssigned` gets it as a parameter and sets it as `ReceivedAt` of the receipt.
- `ScanPage.GetControls` includes the state of every unresolved scan besides its ISBN, because the added text moves the buttons.

**Layout**

- `Features/Sync/OutboxStatus`: icon and number in the app bar while changes are waiting, with the full text as `title` and for screen readers. CSS fades it in after one second, so it does not flicker with every change made online. New `IconName.Waiting`.
- `Features/Sync/OutboxNotice` (Q2): box above the page that lists refusals with what was concerned (title of the volume or series with a link, shop of the order, ISBN) and why, each distinct text once, a limited height with scrolling, and a button that removes them (`CommandDispatcher.DismissRefusalsAsync`). It also shows the storage warning. `MainLayout` puts it and `UpdateNotice` into one fixed container, so that they do not cover each other. It moves no button of a page. `OutboxText` derives title and link from the command and the store.
- The button of the notice uses `ControlLock` (F5): it is locked for a moment after the notice has appeared and after entries or the storage warning were added, as the buttons of the pages are. It only removes the refusals that were rendered, so one that arrives with the tap stays. The links need no lock: they remove nothing.
- `SignOutForm` (Q1): if `WaitingCount > 0`, asks with the `confirm` dialog of the browser, which also works for the icon in the app bar, and only removes the data after the confirmation. The question names the number of changes. Without waiting changes nothing is asked. If the dialog cannot be shown (`JSException`), nothing is removed.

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
| `Scan.AssignmentWaiting` (F1) | The assignment has not been confirmed yet. The volume is received as soon as the server has answered. If you close the app before that, the scan stays in the list and you can receive the volume there. | Die Zuordnung ist noch nicht bestätigt. Der Band wird als erhalten markiert, sobald der Server geantwortet hat. Wenn du die App vorher schließt, bleibt der Scan in der Liste und du kannst den Band dort als erhalten markieren. |
| `Scan.NotSent` (changed) | The scan is stored on this device and is sent as soon as the server can be reached. | Der Scan ist auf diesem Gerät gespeichert und wird gesendet, sobald der Server erreichbar ist. |

Reused for refusals: `SeriesDetail.NotSaved`, `VolumeDetail.DuplicateIsbn`, `Scan.Isbn`. Removed with their last use: `SeriesDetail.Unconfirmed`, `AddSeries.CreateUnconfirmed`.

### Concept and documentation

- `docs/concept.md`
  - 7.1: `ReceivedAt` and `DeliveredAt` are the time of the action on the device, at most the time of the server. Only the sentence "In the latter case an unconfirmed undo cannot be sent again" is replaced (Q3): an undo that is waiting in the outbox is sent in any case and last write wins (see 9), also over a later receipt of somebody else. The sentences about when an undo may be offered stay, also the one about a scan after an undo whose answer was lost: the answers `Conflict` and `Duplicate` still prevent the offer. Last item (F1): the receipt follows the answer to the assignment; if the app is closed before it, the scan stays open and the volume can be received from there.
  - 8.4: scans and receipts are stored on the device and sent later, also after a restart. Remove "It is lost if the app is reloaded ..." and the sending again by hand. Confirming a proposal assigns the ISBN, receives the volume and then resolves the scan, in this order.
  - 9: new item "Outbox" (stored before sending, order, backoff, processing of results, every answer followed by a pull that is repeated until it succeeds, `400` only final if the server answers an empty request, refusals and who shows them, several tabs, storage failure); *Local store*: signing out with waiting changes (Q1).
  - 10: text above the table about the number in the app bar and the notice; rows `/`, `/scan` (also: in the mode Check the notice reports refused scans and assignments, F12), and wherever "sent again" or "not confirmed" is described.
- `docs/architecture.md`: *Client data layer* (path of a command, commands that depend on each other, `CollectionPage`, the sentence "Leaving a page ... suppresses the outcome of a change", path of a pull, local store with the contract for stored commands), *Scan modes*, *Unresolved scans* (steps 1 and 3, closing the app during an assignment), *Client*.

### Tests

New in `tests/Tsundoku.Client.Tests`; a test double `StorageJSRuntime` (`Infrastructure`) keeps the outbox records in memory, can delay a save, and can be handed to a second set of services, which is how tests restart the app:

- `Features/Sync/OutboxTests`: stored before sent; a second command dispatched while the first request is running and whose save is delayed is not part of any request before its save has ended, and is then sent (F3); survives a restart in the original order, also for commands created in the same millisecond; visible in the store after a restart without a connection; everything waiting is sent in one request when the connection returns; growing delay and its reset (`FakeTimeProvider`); no attempt by the timer while offline; duplicate removed; conflict shows the state of the server; a pull that fails after the answer is repeated by the timer without sending the commands again (F4); `FailedPullAfterRejectionIsRepeated` (F13): the only command of a request is rejected with `Deleted` and the pull fails; the timer repeats the pull without sending a command, and the deleted entry disappears; late rejection is undone, reported and still reported after a restart, until dismissed; a rejection its page has shown is not reported, neither at once nor after a restart; a rejection without a page is reported although it came with the first attempt (F8); `ResolveUnresolvedScan` answered with `Deleted` is not reported if the scan was dismissed elsewhere and is reported if the volume was deleted (F6); an acknowledged command stays stored until a pull succeeds; `400` isolates one command, the others are applied, and the isolated one is reported; `NothingIsLostIfEveryRequestIsAnsweredWith400` (F11): with several commands waiting, every request including the empty one is answered with `400`: all commands stay in the store and on the device, nothing is reported, the delay grows, and once the server answers again they are applied in the original order; the same if the endpoint starts to fail after one command of the isolation was answered; an unreadable record does not affect the others; a failed save still sends and warns; a lost answer is repeated with the same `CommandId`.
- `Features/Sync/OutboxStatusTests`, `OutboxNoticeTests`: number, texts, links, removal, storage warning; both cultures; `NewEntryLocksButton`: the button is locked when the notice appears and when an entry is added, and unlocked after the time of `ControlLock` (F5).
- `Features/Sync/LocalStoreTests`: `ModuleMatchesService` covers the new functions and the object store; nothing is saved after `ClearAsync`.
- `Features/Sync/SyncCommandSerializationTests.StoredCommandsStayReadable`: fixed JSON of every command type without the optional values.
- `Features/Sync/CommandDispatcherTests`, `CommandProjectionTests`, `SyncCommandValidatorTests`: time of the action; a time that is already set is kept.
- `Features/Scan/ScanPageTests`: five offline scans with their times; undo offered after a late `Applied` and not after `Conflict` or `Duplicate`; a waiting undo is sent although the volume was received again elsewhere meanwhile (Q3); second scan of a waiting receipt is "Already received"; a receipt rejected after the user has left `/scan` is reported by the notice (F8); a receipt rejected in the mode Check shows `Scan.ReceiptProblem` and no notice (F12).
- `Features/Scan/ScanPageAssignmentTests`:
  - offline scan of an unknown ISBN survives a restart, can be dismissed, and is listed on the dashboard;
  - `WaitingAssignmentIsReceivedWithTimeOfConfirmation` (F2): the answer is lost, the clock moves on by an hour, the repetition is answered; the volume is received without user action, its `ReceivedAt` is the time of the confirmation, and the scan is resolved after the receipt;
  - `RestartDuringAssignmentKeepsScan` (F1), for an existing and a new volume: restart while the assignment waits; the assignment is sent, no resolution is sent, the scan is listed, and "receive" there sends receipt and resolution;
  - `RejectionInCheckModeIsReported` (F12), a theory over a scan, an assignment, a dismissal and a resolution: the user switches to Check before the answer; the refusal is in the store, and still there after a restart. In the mode Receive the same rejection leaves no refusal and shows its reason in the list.
- `Features/Account/SignOutFormTests` (Q1): asks only with waiting changes and names their number; nothing is removed and no form is posted if the user declines or the dialog fails.
- `Layout/MainLayoutTests`: restored commands are sent after the start.

New in `tests/Tsundoku.Server.Tests` (integration, run in CI): `SyncCommandApiTests.ReceiptUsesTimeOfAction` for both commands, with an offset other than zero, with the same `DeliveredAt` of the order item, and limited to the server time; `ClientSynchronizationTests.OfflineReceiptsAreAppliedAfterReconnecting` with five volumes; `SyncCommandApiTests.EmptyRequestIsAnswered`: a request with an empty list gets `200` and no results, because the client now relies on it (F11). `SyncTestClient` has to pass the new dependencies of `SyncService`.

Existing tests that assert the replaced behavior are rewritten to the new one and not dropped without a successor:

- `CommandDispatcherTests`: `UnreachableServerRollsBack`, `UnusableAnswerRollsBack`, `TimeoutRollsBack` now assert that the change stays and is sent again; `StoredCommandWithLostResponseStaysVisible`, `RepeatedFailedCommandKeepsCommandId` use the automatic repetition.
- `Unanswered...` tests of `SeriesDetailPageTests`, `VolumeDetailPageTests`, `OrderDetailPageTests`, `CreateOrderPageTests`, `AddSeriesPageTests`, and `DoubleTapOnTryAgainDoesNotAddVolume`: the page finishes, nothing is added twice.
- `ScanPageTests`: tests with `Unanswered`, `Unconfirmed`, `LostUndo` and `RescanDuringRepetition`; the undo must still never be offered for a receipt that may be somebody else's. `UnansweredUndoIsNotRepeatedAfterVolumeWasReceivedElsewhere` asserts the rule the maintainer has replaced and becomes the test of (Q3).
- `UnresolvedScanQueueTests` becomes `UnresolvedScanTrackerTests`; `ScanPageAssignmentTests.OfflineScanSaysThatItCanBeLost` asserts the new text.
- `ScanPageAssignmentTests` that assert the commands of an assignment, for example `ProposedVolumeIsAssignedAndReceived`, `MissingVolumeIsCreatedWithCover` and `AssigningReceivedVolumeKeepsReceipt`: the resolution now follows the receipt in a request of its own (F1). `RejectedAssignmentKeepsScan` also asserts that no resolution is sent.

### Out of scope

- Pull triggers on visibility, periodically and on `online` without work left (#40); storage persistence and cached covers (#41); last synchronization, connectivity indicator, dashboard section and the notice for an expired session (#42). The existing redirect on `401` stays; because the outbox is stored, its commands are sent after the sign-in.
- Assigning an ISBN offline stays online-only, as the concept says.
- Binding waiting changes to the user who made them (F7), by decision of the lead; see *Follow-up candidates*.

### Open questions

_None._

### Notes

- `Scan.NotStored` ("lost if the app is reloaded") stays for a scan the server rejects at once. This cannot happen with valid scans.
- If the app is closed while an assignment waits, an existing volume also does not get the looked-up cover: it was to follow the answer in a request of its own. This limit exists today and is described in `docs/architecture.md`.
- If the user receives a volume from the list after such a restart while the assignment is still waiting, and the server then rejects the assignment, the receipt stands: the user has confirmed the volume with the book at hand. The notice reports the assignment, and the scan stays open.
- A server that answers a command permanently with `500`, or everything with `400`, blocks the commands after it. They stay stored, and the delay limits the requests. Skipping it would change the order of dependent commands.
- A proxy that answers only one particular command with `400`, but the empty request with `200`, cannot be told from a server that cannot read the command. The command is then dropped and reported.
- While a request hangs, the page that started it stays locked until the timeout, as today. Scanning is not affected.
- #128 describes old values sent by "Try again". This button no longer exists, and a later edit is sent after the assignment and wins. The maintainer may want to close #128 after checking it.

### Revision

Findings of `05-plan-reviewer.md`:

- **F11** (note, `400` for every request empties the outbox): a command is only dropped after the server has answered an empty request with `200`; otherwise `400` is temporary. Checked in `SyncEndpoints.ExecuteCommandsAsync`: an empty list passes all checks and is answered with `200`. Changed: *SyncService*, concept 9, `NothingIsLostIfEveryRequestIsAnsweredWith400`, `EmptyRequestIsAnswered`.
- **F12** (note, rejections unseen in the mode Check): `UnresolvedScanTracker` and `VolumeAssigner` only count as shown in the mode Receive. Checked in `ScanPage.razor`. Changed: *Refusals*, `RejectionInCheckModeIsReported`.
- **F13** (note, no repeated pull if everything was rejected): a due pull is remembered by itself and no longer derived from acknowledged commands. Changed: *SyncService*, `FailedPullAfterRejectionIsRepeated`, Chromium scenario 2.
- F10 and F14 are listed under #75.

Findings of `03-plan-reviewer.md`, addressed in revision 1:

- **F1** (blocking, a closed app loses the receipt of a waiting assignment): the resolve commands leave the request of the assignment, so the scan stays open until the receipt is stored. Checked in `ScanSession.ReceiveAssigned` and `IsbnAssignment.razor`: the resolution after the receipt and the button for a volume that has the ISBN already exist. Changed: *Scan*, `Scan.AssignmentWaiting`, concept 7.1 and 8.4, `RestartDuringAssignmentKeepsScan`, the follow-up candidate, Chromium scenario 5.
- **F2** (blocking, wrong time after a waiting assignment): `ConfirmedAt` is kept with the assignment and becomes `ReceivedAt` of the receipt. `WaitingAssignmentIsReceivedWithTimeOfConfirmation`.
- **F3** (blocking, a running loop could send a command before its save ended): `IsSaved`; the loop stops at the first command without it. `CommandAddedDuringRequestIsStoredBeforeItIsSent` with a delayed save.
- **F4** (note, pull after an answer fails): the same timer repeats the pull as long as one is due (made complete by F13). `FailedPullAfterAnswerIsRepeated`.
- **F5** (note, tap on a notice that has just appeared): `ControlLock` for the button, also when entries are added, and only rendered refusals are removed. `NewEntryLocksButton`.
- **F6** (note, exception for fulfilled rejections): reduced to the only case that exists, the resolution of a scan dismissed elsewhere, and derived from the state after the pull. The cases for deletions and dismissals are gone.
- **F7** (note, another person signs in): out of the run by decision of the lead; listed as follow-up candidate, no longer under *Notes*.
- **F8** (blocking, listed under #75): the rule is general, so it is planned here under *Refusals*; its effect on covers is described under #75.
- Answers Q1 to Q4 were already part of `02-planner.md` and are unchanged: `SignOutForm` (Q1), `OutboxNotice` (Q2), waiting undo and concept 7.1 (Q3), waiting cover (Q4, #75).

### Follow-up candidates

- Receive the volume without another tap if the app was closed while its assignment was waiting. With this plan the scan stays in the list and the user receives it there. A receipt that the server only applies if the volume has the scanned ISBN, like `ResolveUnresolvedScan`, could be stored in the outbox together with the assignment.
- Let the user discard a single waiting change that the server can never process (`500`).
- Waiting changes after another person signs in: after an expired session the local data stays on the device, and the outbox is sent as whoever signs in. `UpdatedBy` and the user of an unresolved scan are then wrong, and `SetVolumeReadOverride` is rejected, with a notice the wrong person sees. It fits #42.

## #75

### Goal

A cover chosen offline is stored on the device and uploaded later. An upload that takes long or fails for a while does not hold up other changes. If the server refuses the image for good, the app does not try again, keeps the previous cover, and tells the user which cover was not accepted and why, also if the user has left the page during the upload.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A permanently refused upload is not retried and does not block other pending commands | `409`, `413` and `415` remove the command that assigns the cover; commands never wait for an upload | `OutboxCoverTests.RefusedCoverIsNotSentAgain` (theory over the three codes), `OutboxCoverTests.RefusedCoverDoesNotBlockOtherCommands`, `OutboxCoverTests.RunningOrFailingUploadDoesNotDelayOtherCommands`; Chromium scenario 3 |
| The other changes of the affected command are not lost | See *Approach*: the affected command contains nothing but the cover; all other commands, also of the same volume, are applied, and a later choice of a cover is not undone by an earlier one (F10) | `OutboxCoverTests.OtherChangesOfVolumeAreApplied`, `OutboxCoverTests.UploadedCoverKeepsItsPlaceAfterRestart` |
| The user is told that the cover was not accepted | On the page if it is still shown, otherwise `OutboxNotice` with title and reason (Q2, F8) | `OutboxNoticeTests.RefusedCoverNamesVolumeAndReason`; `VolumeDetailPageTests` and `SeriesDetailPageTests`: `RefusedCoverIsNotAssigned`, `RefusalAfterLeavingPageIsReported`, `UnreadableCoverAfterLeavingPageIsReported` |
| The concept describes the behavior | 6.2 and 9 | Review |
| English; format, warnings, tests; texts in `en` and `de` | As for #39 | As for #39 |

### Approach

- **`CoverClient`** is split: `PrepareAsync(IBrowserFile)` reads and scales down as today and returns a `CoverUpload` (`Id`, `ContentType`, `Data`) or `null` for a file that cannot be used; `UploadAsync(CoverUpload)` sends it. `CoverUploadStatus` becomes `Stored`, `TooLarge` (`413`), `Unsupported` (`415`), `Conflict` (`409`) and `Failed` (everything else, temporary).
- **Attaching the image**: `CollectionPage` gets `SubmitCoverAsync(SyncCommand command, Func<Task<CoverUpload?>> prepare, Action showRefusal)`, which `VolumeDetailPage` and `SeriesDetailPage` use with `SetVolumeCover`/`SetSeriesCover`. It prepares the image and passes it with the command to the dispatcher. The image is saved in the same record as its command. Covers from AniList and the metadata lookup stay online-only and keep `PrepareAndSubmitAsync`.
- **Sending** (F9): **commands never wait for an upload.**
  - Images are uploaded beside the strict order of the requests, one at a time and only after their record is saved. This is safe because an upload only stores the image and changes no entity the feed contains.
  - `SendAsync` leaves out a command whose image is not uploaded yet. With `Stored`, the command joins the order *behind all commands waiting at that moment*, and sending starts. It therefore also follows the command that creates its volume.
  - **With `Stored`, the image is also removed from memory and from the record on the device** (F10, `LocalStore.DropCoverImageAsync`), and the command is an ordinary one from then on. Joining the order, leaving memory and queuing this write happen in one step without waiting in between. Because `LocalStore` writes in the order of the calls, a later command is never on the device while an uploaded cover before it still has its image. Sending does not wait for this write.
  - `Failed`: a second timer with the same delays (5 s, doubled up to 5 minutes) repeats the upload with the same ID. Only a successful upload and a returning connection reset it. Other changes neither trigger nor delay it, so a slow uplink does not start 5 MB again with every scan. A newly chosen cover is tried at once.
  - A permanent refusal: the command is removed from the store and answered locally with `Rejected`/`CoverNotFound`, which is what the server would answer.
  - After a restart (F10) the order is the one of the device, which is the order of the dispatches:
    - A cover **without** image was uploaded before. It is sent in its place, before every later command, so a later cover, removal or deletion wins as the user meant it. It also stands behind the creation of its volume.
    - A cover **with** image has no later cover command for the same volume or series and no deletion of it behind it, because those would have dropped it (next item). It is uploaded and joins the order behind the waiting commands as above. If the app was closed between the upload and the removal of the image, the server answers the repeated upload with `204`.
- **Covers that are no longer wanted**: a cover whose image is not uploaded yet is dropped without a notice if this device dispatches a later cover command for the same volume or series (replace or remove), or deletes it, directly or with its series or edition (`AddPending` sees that the entity has left the view). Without this rule, the older cover could win over the later choice, or the user would be told that the cover of a volume they have deleted themselves was not saved. The record is removed in the transaction that saves the later command, and the answer to an upload that is still running is ignored. A cover that is already uploaded is not dropped: its command stands before the later one in the order, in memory as well as on the device (F10).
- **Decision about the affected command**: it is dropped as a whole. The concept (6.2) gives the cover a command of its own, so it carries no other change; the previous cover stays. `CreateSeries` also has a `CoverImageId`, but its cover is stored online before the series is created and never goes through the outbox, so no code for removing a cover from it is added.
- **View** (Q4): until the image is uploaded, the store leaves the command out of the projection, so the pages show the current cover and a hint (`CollectionStore.HasWaitingCover(entityId)`). Otherwise `<img>` would request a cover the server does not have and not load it again after the upload. Leaving it out also keeps the version right: commands dispatched meanwhile are based on the version the server has, because they are sent before the cover, and they stay right if the cover is refused.
- **Reporting** (F8), with the rule of *Refusals* under #39:
  - Refused with the first attempt while the page is shown: `VolumeDetail.CoverRefused` on the page, as today.
  - Refused after the user has left the page or opened another volume, with a later attempt, or after a restart: the notice, with the reason `CoverTooLarge`, `CoverUnsupported` or `CoverConflict`. The record is kept without the image.
  - `PrepareAsync` cannot use the file: on the page as today. If the page is no longer shown, `SubmitCoverAsync` passes the command with the reason `CoverUnreadable` to `CommandDispatcher.ReportRefusalAsync`, which stores it as a refusal like the others. This is a real case: the browser finds the file through the input element, so leaving the page while a large photo is still being read makes reading fail. Nothing was sent, but the user believes to have set a cover.
- The images of waiting covers are kept in memory as well. Each has at most 5 MB, and few are chosen offline, so loading them separately is not worth a second way.

### Data and migrations

_None_ on the server. The image is part of the `outbox` record of #39 until it is uploaded (F10).

### Localization and configuration

| Key | en | de |
|---|---|---|
| `Outbox.Cover` | Cover of {0} | Cover von {0} |
| `Outbox.CoverTooLarge` | The cover was not accepted because the image is larger than {0} MB. Nothing else was lost; the previous cover is kept. | Das Cover wurde nicht angenommen, weil das Bild größer als {0} MB ist. Sonst ging nichts verloren; das bisherige Cover bleibt erhalten. |
| `Outbox.CoverUnsupported` | The cover was not accepted because the file is not a JPEG, PNG or WebP image. Nothing else was lost; the previous cover is kept. | Das Cover wurde nicht angenommen, weil die Datei kein JPEG-, PNG- oder WebP-Bild ist. Sonst ging nichts verloren; das bisherige Cover bleibt erhalten. |
| `Outbox.CoverConflict` | The cover could not be stored. Choose the image again. | Das Cover konnte nicht gespeichert werden. Wähle das Bild erneut aus. |
| `Outbox.CoverUnreadable` (F8) | The cover was not saved because the image could not be read or is not a JPEG, PNG or WebP image. Choose it again. | Das Cover wurde nicht gespeichert, weil das Bild nicht gelesen werden konnte oder kein JPEG-, PNG- oder WebP-Bild ist. Wähle es erneut aus. |
| `Outbox.CoverWaiting` (Q4) | The new cover is shown here as soon as it has been uploaded. | Das neue Cover wird hier angezeigt, sobald es hochgeladen ist. |

Removed with its last use: `VolumeDetail.CoverNotUploaded` and the members `CoverNotUploaded` of `VolumeDetailProblem` and `SeriesDetailProblem`. Only the upload of a chosen file uses them; the covers from AniList have problems of their own.

### Concept and documentation

- `docs/concept.md` 6.2: after the paragraph about `PUT /api/covers/{id}`, which answers are permanent and what the client does then. 9, *Push*: the outbox stores the image with the command, uploads it beside the other changes, removes the image from the device once it is uploaded, sends the command after the upload, repeats temporary failures, drops the assignment after a permanent refusal and reports it, and drops a waiting cover that was replaced or whose volume or series the user has deleted. 10: rows `/volumes/{id}` and `/series/{id}` (waiting cover; a refusal after leaving the page is reported by the notice).
- `docs/architecture.md`: *Covers* (upload) and *Client data layer*.

### Tests

- `Features/Sync/OutboxCoverTests` (new): upload precedes its command; image survives a restart; `UploadedCoverKeepsItsPlaceAfterRestart` (F10), a theory over a later removal, a later cover from AniList, a later chosen cover and a later deletion, for volume and series: cover A is uploaded, the answer to its command is lost, the later change is made, the app restarts. The record of A has no image, A is not uploaded again, its command is sent before the later one, the later change is what the server ends with, and nothing is reported. For the later chosen cover, its own upload fails once after the restart; for an app closed before the image was removed from the record (delayed write) the image is uploaded again, and the cover is assigned once; the same later changes with a restart while A is *not* uploaded: A is gone and is never sent; a temporary failure (`500`, timeout, no connection) is repeated with the same ID and growing delay; `RunningOrFailingUploadDoesNotDelayOtherCommands` (F9): commands dispatched while an upload runs or after it has failed are sent at once, and they do not start the upload again; `409`, `413`, `415` are final; commands before and after, also for the same volume, are applied; a cover for a volume that is still waiting to be created is sent after its creation; the later of two chosen covers wins, and removing the cover wins over a waiting one; deleting the volume, its edition or its series drops the waiting cover without a notice; refusal is kept until dismissed, without the image; the store shows the previous cover until the upload; the base version of a command dispatched meanwhile is the one of the server, with a stored and with a refused cover.
- `Features/Covers/CoverClientTests`: adapted to the split and the new statuses.
- `VolumeDetailPageTests`, `SeriesDetailPageTests`:
  - cover chosen offline shows the hint and is assigned later, also after leaving the page;
  - `RefusalAfterLeavingPageIsReported` (F8): leave during the first upload, answer `415`; the store has one refusal with the reason, and `OutboxNotice` shows title and reason;
  - `UnreadableCoverAfterLeavingPageIsReported` (F8): leave during the preparation, which then fails; the same expectation with its reason, and nothing is uploaded;
  - `RefusedCoverIsNotAssigned` also asserts that there is no refusal in the store, because the page has shown it;
  - `FailedUploadIsReported` (F14, `500` in both classes, no answer only for the volume) asserts `CoverNotUploadedText` today, which is removed. It becomes `FailedUploadIsRepeated`: no problem is shown, the page shows the previous cover with the hint `Outbox.CoverWaiting`, its controls are enabled (on `SeriesDetailPage` the cover form is closed), and no command is sent. After the delay the image is uploaded again with the same ID, the cover is assigned, and the hint disappears. The constant `CoverNotUploadedText` goes in both classes;
  - `FailedCoverForOtherVolumeIsIgnored`: the page of the other volume still shows nothing; for `413` the refusal is in the store, for `500` the upload is repeated, for `201` with a lost answer to the command the command is repeated.

### Out of scope

- Showing stored covers offline (#41).
- A cover from AniList that cannot be stored after the user has left the page stays unreported, as today: it is an online-only request and not part of the outbox.

### Open questions

_None._

### Notes

- The server never deletes covers of series and volumes. A repeated upload therefore ends with `204` and not with a false `409`, and a command whose image is no longer on the device still finds its cover. Only a database that was replaced in the meantime leads to `CoverNotFound`, which is reported like every refusal.
- A limit with several tabs: if two tabs have loaded the same cover that is not uploaded yet and the user replaces or removes it in one of them, the other tab still uploads and assigns it. This needs two open tabs during one offline phase. Removing the cover again corrects it.
- If something else of the volume was changed while its cover waited, the cover command is based on an older version. The server logs a conflict and applies it all the same; the user sees nothing of it.

### Revision

Findings of `05-plan-reviewer.md`:

- **F10** (blocking, an older cover wins over a later choice after a restart): I took the suggestion. The image leaves the record once it is uploaded, so the command keeps its place on the device. The rule for covers that are not uploaded covers the other half, so no stored cover with an image has a later choice behind it. Changed: *Sending*, *Covers that are no longer wanted*, `dropCoverImage` in the local store, concept 6.2 and 9, `UploadedCoverKeepsItsPlaceAfterRestart`, Chromium scenario 3.
- **F14** (note, `FailedUploadIsReported` missing): named for both classes with what it asserts afterwards; the wrong statement about `RefusedCoverIsNotAssigned` is gone.

Findings of `03-plan-reviewer.md`, addressed in revision 1:

- **F8** (blocking, nobody is told if the user leaves during the first upload): a refusal is stored with the answer and only removed again if the page has shown it. The same rule serves all other changes, so it is planned under #39 (*Refusals*). Decided for `PrepareAsync`: a file that turns out to be unusable after the page was left is reported in the same notice. Tests for volume and series: `RefusalAfterLeavingPageIsReported`, `UnreadableCoverAfterLeavingPageIsReported`; Chromium scenario 3.
- **F9** (note, a failing upload holds up every later change): uploads run beside the order of the commands, with a delay of their own. I did not take the suggestion to hold back later commands of the same entity, because others can depend on those: if one volume gives up an ISBN and another one gets it, sending the second change first ends in a false `DuplicateIsbn`. Nothing depends on a cover command, so only that one is late. This needs the new rule for covers that were replaced or deleted meanwhile, and it replaces the raised version of the first plan: the command is now left out of the projection.
- Answers Q2 and Q4 are unchanged: notice with title and reason; previous cover with a hint.

### Follow-up candidates

_None._

## Whole run

### Order of the implementation

1. Time of the action (shared, server, projection). 2. Local store and outbox in store, service and dispatcher, with refusals and their tests. 3. Pages. 4. Scan. 5. Covers. 6. App bar, notice, sign-out. 7. Documentation. 8. Chromium check.

### Chromium check requested by the maintainer

The implementer runs it after the tests pass; the reviewer repeats it with the same script. The script is committed to `squad/work/durable-outbox/chromium/check.js`, which the lead removes with the folder before the pull request. Screenshots are written outside the repository.

- **Setup:** `dotnet publish src/Tsundoku.Client -c Release -o <temporary folder>`. A Node script serves `wwwroot` on `http://localhost:<port>` with `index.html` as fallback and with the headers of `SecurityHeadersMiddleware`, and answers `GET /api/account/me`, `GET /api/sync/changes`, `POST /api/sync/commands` and `PUT`/`GET /api/covers/{id}` from memory; scenario 5 also needs `GET /api/metadata/isbn/{isbn}`. The stub applies commands, remembers their `CommandId`, records time and order of all requests, and can refuse, delay and drop answers. The published build is required, because only its service worker starts the app offline. This way was checked with the current code before the first version of the plan: the app loads, `context.setOffline(true)` followed by `page.reload()` shows the stored collection, and `setOffline(false)` sets `navigator.onLine` again. Wait for `navigator.serviceWorker.ready` before going offline.
- **Scanner:** the camera is replaced in the published copy by a stub of `js/barcode-scanner.js` that reports an ISBN through `OnBarcodesRead`. The hash of the file in `service-worker-assets.js` has to be updated, otherwise the service worker is not installed.
- **Scenario 1 (#39):** go offline; scan five volumes and one unknown ISBN; change another volume on its page. The changes are visible and the number is correct. Reload while offline, then also close the page and open a new one in the same context: changes, number and unresolved scan are still there. Wait a few seconds, go online: without any user action the stub gets every command exactly once, in the original order, with `receivedAt` before the time of the connection; the number disappears and `outbox` in IndexedDB is empty.
- **Scenario 2:** the browser stays online, but the stub drops the connections. The changes wait, the delay grows, and they arrive after the stub answers again. An answer lost after applying leads to `Duplicate` and no second effect. If only the pull after an answer fails, it is repeated without user action and without sending the command again, also if the command was rejected with `Deleted` (F13). While the stub answers everything under `/api` with `400`, the changes stay and the number does not drop (F11).
- **Scenario 3 (#75):** offline, choose a cover for two volumes and change the status of one of them; reload; online the stub refuses one image with `415`. It is uploaded once, the other cover and the status are applied, and the notice names volume and reason, also after another reload, until it is closed. Then, online, choose a cover, delay the answer to the upload, leave the page, scan a book (its receipt arrives before the upload is answered), and answer `415`: the notice appears on the page shown by then, with its button locked at first. Last (F10), let the stub store an upload but drop the connections of the commands; remove the cover on the page; reload; let the stub answer: there is no second `PUT`, the assignment arrives before the removal, and the volume has no cover.
- **Scenario 4 (Q1):** signing out with waiting changes asks; declining keeps them.
- **Scenario 5 (F1):** confirm the assignment of an unknown ISBN while the stub drops the connections; reload; let the stub answer. The ISBN is assigned, the scan is still listed, and receiving the volume there sends receipt and resolution.
- **Layout:** 390 x 844 and 1280 x 800, `en` and `de`. Full screenshots of `/`, `/scan` (waiting receipt, waiting assignment, unresolved scan, rejected receipt), `/volumes/{id}` (waiting cover), `/series/{id}` and `/orders/{id}` after an unanswered change, each with a three-digit number in the app bar and a long user name, and the notice with one and with many entries, also together with the update notice. Look for: no horizontal scrolling (`scrollWidth <= clientWidth`), nothing cut off in the app bar, the notice covers neither the navigation nor its own button, no violation of the Content Security Policy and no error in the console except failed requests while offline.
- **Result in the implementer's handover:** command, browser version, one line per scenario and per width and language with the observed result, and the paths of the screenshots.

### Environment

- `docker info` fails here, so the tests run with `--filter "Category!=Integration"`. The integration tests named above run for the first time in CI.
- I read the issues and their comments through `gh api`. The prompt names the findings to address (10 to 14); it contained no intended solution, suspected cause or hoped-for verdict.
