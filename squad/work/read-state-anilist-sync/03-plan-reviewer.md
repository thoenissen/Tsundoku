Role: plan-reviewer
Commit: ba553d1
Verdict: #32: approve; #111: approve

First review of the run (`01-planner.md` had none). Reviewed: `02-planner.md`. Nothing was built or executed; every check below is based on reading.

## #32

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Approach, Shared, `UserDto` ("No subject") | The statement does not hold for a user whose sign-in carries neither a name nor a preferred user name: the display name is then the subject itself, and the feed sends it to all users. | `UserProvisioningService.GetDisplayName` ends with `name = subject`; the remarks of `ChangeFeedService` give the subject as the reason why users are not in the feed | Keycloak normally sends `preferred_username`, so this is an edge case. Do not claim in the code comments or the concept that the subject can never be in the feed, or name the exception. Changing the fallback is outside the issue |
| 2 | note | Tests, `ClientSynchronizationTests.ProjectionMatchesServerForReadOverrides` | The existing tests of this kind compare `CollectionSnapshot`, which only holds volumes, orders and order items. The plan does not name it. Used unchanged, the new test would pass without comparing any override. | `tests/Tsundoku.Server.Tests/Features/Sync/CollectionSnapshot.cs` | Add the overrides to the snapshot, or compare `GetVolumeReadOverrides()` directly, including the versions |
| 3 | note | Approach, Server, handler step 3 | If a second device created its own override, the conflict is logged with `command.EntityId`, an ID that is stored nowhere. "Logged conflict" is true, but the entry does not lead to the changed row. | `SyncCommandExecutor.LogOverruledChange` logs `command.EntityId`; `SyncCommandOutcome` only carries the version | Accept it, or let the handler log the ID of the row. No change to the executor is needed for the issue |
| 4 | note | Approach, Client display, `VolumeDetailPage` | The new card is above the buttons for cover, edit and delete, and its height follows the number of users. A pull that brings a new user moves these buttons without a lock. The plan adds only "the signed-in user is known" to `GetControls()`. | `VolumeDetailPage.razor` places the order history below all buttons for this reason (comment there); `ControlLock` only reacts to `GetControls()` | Add the number of listed users to `GetControls()` |
| 5 | note | Concept and documentation | `docs/architecture.md` says that commands checked by the client are never rejected as `Invalid`, because the server applies the same rules. Handler step 1 adds an `Invalid` that the shared validator cannot detect. The document also lists the features whose handlers the executor calls, and the steps to add a command. | `docs/architecture.md`, step 4 of the path of a command and the list about `AddSeriesPage` | Mention the check of the user and `Features/Progress` where the document describes the executor |

### Previous findings
_N/A._

### Maintainer questions
_None._

### Checked
- **Coverage:** both functional criteria have unit, component and integration tests; each scope item (resolver, entity and command, grid, volume page) has files and tests. Out of scope is stated and reasoned.
- **Maintainer answers:** all four answers and the announced details of `00-lead.md` are in the approach, the concept changes and the tests. The first-match order gives the intended result for volume 0 (unread with progress 0, read from progress 1, read if completed or repeating) and for `Repeating`.
- **Premise, server:** `SyncCommandOutcome.Changed` / `Unavailable`, `OrderItemUpdater.RemoveItemsAsync` and its three callers, `IAuditUserProvider`, `FindIncludingDeletedAsync` and the lock taken by the executor before the handler exist as described.
- **Premise, users in the feed:** `app_users` has its trigger since `AddChangeSequenceTrigger`; before that commit `VersioningInterceptor` drew values with `nextval`, so no existing user has the value 0 and no backfill is needed. The cursor of the client is only held in memory, so an updated client starts with 0.
- **Premise, client:** `CollectionState`, `CollectionStore`, `CommandProjection.DeleteVolume` (reached by editions and series), `CollectionPage.SubmitAsync`, the cached result of `AccountService` and `CurrentUserResponse.Id` match the plan. `OrderVolumePicker` is the only other user of `VolumeTile`.
- **Existing tests:** `CursorIsKeptWithoutChanges` and `UsersAndCoverImagesAreNotReturned` are the tests that assert a feed without users. `ReadingProgressMovesCursor` still holds, because the progress is written after the users. `EveryCommandTypeIsHandled` compares all registered command types.
- **Concept:** 6.1, 6.2, 7.2, 9 and 10 were compared with the plan; each deviation is listed and answered by the maintainer.
- **Conventions:** `EntityBase`, no owned types, explicit soft delete of the overrides, migration with trigger and its removal in `Down`, filtered unique index like `ReadingProgress`, own command, no new setting, texts in both languages, no component that injects `SyncService`.
- **Tests:** the named tests fail without the change, apart from finding 2. Behavior that needs the database has integration tests.
- **Simplicity:** the types follow existing patterns; `UserId` in the command is justified by the pure projection and the change of the user on a device. The pull after unlinking is needed, because the grid now shows progress and avatars.

### Follow-up candidates
_None._

## #111

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| _None._ | | | | | |

### Previous findings
_N/A._

### Maintainer questions
_None._

### Checked
- **Coverage:** start, pull after the success, a message for `409`, `429`, `503`, `502` and every other failure, the waiting time, the condition for the button and the lock each have a named test. `EveryProgressSyncStatusHasText` covers the composed keys, which `KeysUsedInComponentsExist` cannot find.
- **Premise, endpoint:** `ReadingProgressEndpoints` answers `204`, `409`, `429` and, through `AniListEndpoints.CreateFailureResponse`, `503` or `502`. `Retry-After` is set for `429` and `503` in whole seconds. The limit of 90 seconds (`ManualTimeout`) includes the wait for the gate, so the default timeout of `HttpClient` is sufficient.
- **Premise, no API client:** `ReadingProgressSyncService` only needs the stored token, so the button does not have to depend on `IsConfigured`.
- **Premise, section:** `LoadAsync` keeps `_message` and requires that `_isBusy` is reset first; `_message` is part of `GetControls()`; `_isBusy` disables the `fieldset`; `VisibleMessage` only hides the message of a successful link. The reload after `NotLinked` is possible as planned.
- **Existing tests:** the six tests named in the plan are the ones that assert the exact buttons of a usable link.
- **Concept:** 8.1 contains the quoted sentence; 9 and 10 are updated as the issue asks.
- **Conventions:** the pull is in a client service like in `SystemSettingsClient`, which `DataAccessConventionTests` requires. No new setting, texts in both languages.
- **Simplicity:** client only, no new server code or abstraction.

### Follow-up candidates
_None._

## Whole run
- Dependencies: #31 and #21 are closed; #32 comes before #111 in this run.
- Since `eb57463` only files below `squad/work/` have changed, so the plan and this review describe the same code.
- The Chromium check of `00-lead.md` is in the plan with pages, widths, languages and states. Docker is not available here, so the integration tests only run in CI.
