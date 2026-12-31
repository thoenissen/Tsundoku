Role: planner
Commit: 350a6d4
Verdict: plan ready

This is the whole plan and replaces `01-planner.md`. It contains the maintainer's answers recorded in `00-lead.md`; `Revision` lists where each one went.

## #32

### Goal

The volume grid of a series shows on every tile who has read the volume and who is currently reading it. The page of a volume lists the read state of every user. The signed-in user can set their own read state manually, which takes precedence over AniList, and can return to AniList. Two rules of 7.2 change with it: volume 0 counts as read only from a progress of 1, and a series the user is reading again counts as completely read. The state is derived from the progress #31 already synchronizes; nothing derived is stored.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Two users with different AniList progress see different read states | `ReadStateResolver`, users in the change feed, `VolumeReadStates`, avatars on `VolumeTile`, list on the volume page | `ReadStateResolverTests`; `SeriesDetailPageTests.ReadersAreShownPerVolume`; `VolumeDetailPageTests.ReadStateOfEveryUserIsShown`; integration `ReadingProgressApiTests.UsersHaveDifferentReadStates` |
| Overrides take precedence over AniList | First rule of `ReadStateResolver`; `SetVolumeReadOverrideCommand` | `ReadStateResolverTests.OverrideTakesPrecedence`; `VolumeDetailPageTests.OverrideReplacesStateOfAniList`; integration `VolumeReadOverrideApiTests` |
| Resolver in `Tsundoku.Shared` implements 7.2 in its changed version, with unit tests (scope) | `ReadStateResolver` | `ReadStateResolverTests`, one case per rule and boundary |
| Volume grid and volume detail (scope) | `VolumeTile`, `VolumeReadStateSection` | `VolumeTileTests`, `VolumeDetailPageTests`, Chromium check |
| English only, formatted, no warnings, tests pass | Whole run | Final check of the reviewer |
| All new UI texts in `en` and `de` | Resource keys below | `SharedResourcesTests` (existing key comparison, plus `EveryReadStateHasText`) |

### Approach

**Shared (`src/Tsundoku.Shared`)**

- `Features/Progress/ReadState.cs`: enum `Unread`, `CurrentlyReading`, `Read`. Client-side only, never sent.
- `Features/Progress/ReadStateResolver.cs`: static, `ReadState Resolve(decimal volumeNumber, ReadingProgressDto? progress, VolumeReadOverrideDto? readOverride)`. The first matching rule decides:
  1. An override exists → `Read` or `Unread` according to `IsRead`.
  2. List status `Completed` or `Repeating` → `Read`, whatever the progress and the number are.
  3. `ProgressVolumes >= 1` and number `<= ProgressVolumes` → `Read`. The first condition only matters for volume 0, which would otherwise be read with progress 0.
  4. List status `Current` and number `== ProgressVolumes + 1` → `CurrentlyReading`.
  5. Otherwise, also without progress → `Unread`.
- `Features/Progress/VolumeReadOverrideDto.cs`: `SyncEntityDto` with `UserId`, `VolumeId`, `IsRead`.
- `Features/Progress/SetVolumeReadOverrideCommand.cs`: `UserId`, `VolumeId`, `required bool? IsRead`; `null` removes the override. One command with a mentioned `null` follows `SetVolumeCoverCommand`.
  - `EntityId` is the ID of the override and `BaseVersion` its version (`0` and a new ID if there is none). Using the ID of the volume instead would report a conflict whenever the volume itself had changed.
  - The command carries `UserId` so that `CommandProjection` stays a pure function, and so that a command queued by one user is not applied to another one who signs in on the same device.
- `Features/Account/UserDto.cs`: `SyncEntityDto` with `DisplayName` and `AvatarImageId` only. No subject, culture, AniList name or ID, token or expiry.
- `Features/Sync/SyncChangesResponse.cs`: `Users` and `VolumeReadOverrides`. `SyncCommand.cs`: `[JsonDerivedType]` `SetVolumeReadOverride`. `SyncCommandValidator.cs`: `UserId` and `VolumeId` must not be empty.

**Server (`src/Tsundoku.Server`)**

- `Features/Sync/ChangeFeedService.cs`, `SyncDtoMapper.cs`: return users and overrides from the same snapshot and include both in the cursor. Users belong into the feed because pages read only from the store. `app_users` has had the change-sequence trigger since `AddChangeSequenceTrigger`, and earlier versions already assigned sequence values, so no backfill is needed. The class remarks currently say that users are not part of the feed; change them.
- `Features/Progress/VolumeReadOverrideCommandHandler.cs`, called by `SyncCommandExecutor`, registered in `SyncExtensions`. Steps, under the lock the executor already holds:
  1. `command.UserId` differs from `IAuditUserProvider.GetCurrentUserId()` → `Rejected(Invalid)`, because users only override their own read state. The user no longer exists → `Rejected(NotFound)`.
  2. Volume missing or deleted → `SyncCommandOutcome.Unavailable(volume)`.
  3. Look the active override up by user and volume, not by `EntityId`. If there is one, set or remove it and return `Changed(command, entity)`. Two devices that each created an override therefore end in last write wins with a logged conflict instead of a unique violation.
  4. No active override and `IsRead` is `null` → `Applied`, nothing changes.
  5. `EntityId` is already taken → a tombstone is rejected as `Deleted`, any other row as `AlreadyExists`. Otherwise add the override.
- `Features/Progress/VolumeReadOverrideUpdater.cs`: `RemoveOverridesAsync(volumeIds, cancellationToken)`, the counterpart of `OrderItemUpdater.RemoveItemsAsync`. `VolumeCommandHandler`, `EditionCommandHandler` and `SeriesCommandHandler` call it where they remove the order items, because children are never deleted by a cascade.

**Client data layer (`src/Tsundoku.Client/Features/Sync`)**

- `CollectionState` (both constructors), `CollectionStore`: `Users`, `VolumeReadOverrides`; queries `GetUsers()` ordered by ID (creation) and `GetVolumeReadOverrides()`; both in `ApplyChanges`.
- `CommandProjection`: case for the new command with the same rules as the server. `DeleteVolume` also deletes the overrides of the volume, which covers editions and series.

**Client display**

- `Features/Progress/VolumeReadStates.cs`: built once per rendering from the store and the series. It groups progress and overrides by user, so a large grid does not query the store per tile. `GetStates(VolumeDto)` returns one `VolumeReadState` (`User`, `State`) per user, in the order of `GetUsers()`.
- `Features/Progress/UserAvatar.razor(.cs)`: the image `api/covers/{AvatarImageId}`, or the first letter of the display name in a circle if there is no avatar. CSS classes only; the Content Security Policy blocks inline styles.
- `Features/Volumes/VolumeTile.razor(.cs)`: optional parameter `ReadStates`, empty by default. Below the number: avatars of the users who have read the volume, then, set apart from them, the users who are currently reading it, each as a small book icon together with the avatar. `Title` and the visually hidden text name the users, so the information is not only visual. Unread users are not shown on a tile.
- `Features/Series/EditionSection.razor(.cs)`, `SeriesDetailPage.razor(.cs)`: pass the states on. `OrderVolumePicker` stays as it is and shows no readers.
- `Features/Progress/VolumeReadStateSection.razor(.cs)`: card on the volume page with one row per user (avatar, name, state), and only for the signed-in user three buttons "From AniList", "Read", "Unread" with `aria-pressed`, like `VolumeStatusButtons`. It only raises an event.
- `Features/Volumes/VolumeDetailPage.razor(.cs)`: shows the card after the one for the status, inside the `fieldset` and only while no form is open. The ID of the signed-in user comes from `AccountService.GetCurrentUserAsync()`, whose result is cached; without it only the list is shown. Whether the user is known decides about controls, so it belongs into `GetControls()`. Choosing the active option sends nothing. Commands go through `SubmitAsync`, so locking, retry and messages work as for the status.
- `Features/Volumes/VolumeCommands.cs`: `SetReadOverride(volume, userId, current, isRead)`.
- `Components/IconName.cs`, `Icon.razor`: `Reading` (open book). `wwwroot/css/app.css`: avatar, row of readers on a tile (wraps, usable at the minimum tile width of 4rem and on a selected tile), user list, three-column button group.
- `Features/AniList/AniListLinkClient.cs`: `UnlinkAsync` pulls after a success, as `SystemSettingsClient` does. The server deletes progress and avatar, and without the pull the grid would keep showing both until a reload. The result of unlinking does not depend on the pull.

Visible details the maintainer was told about: a letter replaces a missing avatar; the volume page lists every user, those without AniList as unread until they set an override. All clients show the users in the same order.

### Data and migrations

- `src/Tsundoku.Data/Entities/VolumeReadOverride.cs` (`EntityBase`; `UserId`, `VolumeId`, `IsRead`), `Configurations/VolumeReadOverrideConfiguration.cs`, `DbSet` `VolumeReadOverrides`.
- Foreign keys to `app_users` and `volumes`. Unique index on user and volume with the filter `NOT is_deleted`, like `ReadingProgress`.
- Migration `AddVolumeReadOverride` with `CreateChangeSequenceTrigger("volume_read_overrides")` in `Up` and `DropChangeSequenceTrigger` in `Down`.

### Localization and configuration

| Key | `en` | `de` |
|---|---|---|
| `ReadState.Title` | Read state | Lesestatus |
| `ReadState.Read` | Read | Gelesen |
| `ReadState.CurrentlyReading` | Currently reading | Wird gerade gelesen |
| `ReadState.Unread` | Unread | Ungelesen |
| `ReadState.ReadBy` | Read by {0} | Gelesen von {0} |
| `ReadState.CurrentlyReadBy` | Currently being read by {0} | Wird gerade gelesen von {0} |
| `ReadState.Own` | Your read state | Dein Lesestatus |
| `ReadState.FromAniList` | From AniList | Aus AniList |
| `ReadState.Hint` | A read state set here takes precedence over AniList. | Ein hier gesetzter Lesestatus hat Vorrang vor AniList. |

No new settings.

### Concept and documentation

- `docs/concept.md` 6.1: add read overrides to the entities whose writers take the lock first.
- 6.2: `VolumeReadOverride` is unique per user and volume, ignoring tombstones; removing it returns to AniList; it is deleted with its volume and stays when AniList is unlinked.
- 7.2: the rules change to the list in `Approach`:
  - rule 2 becomes `COMPLETED` or `REPEATING` → read, with the consequence that a user who reads a series again gets no "currently reading" marker;
  - rule 3 becomes `ProgressVolumes >= 1` and `Volume.Number <= ProgressVolumes` → read, with the reason: volume 0 is not read before the first volume;
  - add that a user without progress and override has not read the volume, and that users only set and remove their own overrides, which the server enforces.
- 9: the feed contains users with ID, display name and avatar only, and the overrides. This replaces "but neither users nor cover images"; cover images stay out of the feed, and the avatar is requested as a cover. Add `SetVolumeReadOverride` to the commands and the override to the rule that a deletion stands.
- 10: `/series/{id}` (avatars of the readers; book icon with avatar for users who are currently reading), `/volumes/{id}` (list per user and the three options).
- `docs/architecture.md`: path of a pull (users, overrides), deletion of overrides, `VolumeReadStates`, pull after unlinking.

### Tests

Client (`tests/Tsundoku.Client.Tests`; the tests of shared rules are there as well):

- `Features/Progress/ReadStateResolverTests`: every rule; the order (an unread override beats `Completed` and `Repeating`, a read one beats missing progress); number equal to, below and above the progress; 2.5 with progress 2 and 3; progress + 1 is `CurrentlyReading` only with `Current`, and unread with `Planning`, `Dropped`, `Paused` or no status; `Completed` and `Repeating` are read for every number, also with progress 0 and for progress + 1; volume 0 is unread with progress 0 (`Planning` and `Current`), read with progress 1, and read with progress 0 if completed or repeating; with `Current` and progress 0, volume 1 is `CurrentlyReading`; everything is unread without progress.
- `Features/Progress/VolumeReadStatesTests`: two users with different progress; progress of another medium is ignored; both editions of a series get the same state; an override only affects its user and volume.
- `Features/Sync/CommandProjectionTests`: override created, changed, removed, set again; no effect for a deleted volume; another user's override stays; deleting volume, edition and series deletes the overrides.
- `Features/Sync/CollectionStoreTests`, `SyncCommandValidatorTests`, `SyncCommandSerializationTests` (a command without `isRead` is malformed). Extend `SyncTestData` and `CollectionServerStub`, which rejects unknown entity types.
- `Features/Volumes/VolumeTileTests`: avatars of readers, letter without avatar, book icon with the avatar for a user who is currently reading and only for that user, names in the tooltip and the hidden text, unchanged tile without readers.
- `Features/Series/SeriesDetailPageTests.ReadersAreShownPerVolume`: two users, different tiles.
- `Features/Volumes/VolumeDetailPageTests`: `ReadStateOfEveryUserIsShown`, `OverrideReplacesStateOfAniList` (command with user, volume and version), `OverrideIsRemoved`, `ActiveOptionSendsNothing`, `RejectedOverrideIsReported`, no buttons without a signed-in user.
- `Features/AniList/AniListLinkClientTests`: unlinking pulls; a failed pull keeps the success; a failed unlink does not pull.
- `Localization/SharedResourcesTests.EveryReadStateHasText`.

Server (`tests/Tsundoku.Server.Tests`):

- Unit: `Data/TsundokuDbContextTests.VolumeReadOverrideIndexIsUniqueAndFiltered`; `MigrationsMatchModel` exists.
- Integration, new `Features/Sync/VolumeReadOverrideApiTests`: create, change, remove, set again; two users override the same volume independently; another user's ID is rejected as `Invalid` and stores nothing; a second device with another `EntityId` ends as `Conflict` with one active row; a tombstoned `EntityId` is rejected as `Deleted`; deleted volume; deleting volume, edition and series.
- Integration, `ChangeFeedApiTests`: users move the cursor. Two existing tests assert the old contract and change with it: `CursorIsKeptWithoutChanges` expects cursor 0 although a user is signed in, and `UsersAndCoverImagesAreNotReturned` expects no users. The latter now asserts that cover images are missing and that a user has exactly the properties `id`, `version`, `isDeleted`, `displayName`, `avatarImageId`.
- Integration, `ReadingProgressApiTests.UsersHaveDifferentReadStates`: two linked users with different lists; the store of one client resolves different states for the same volume.
- Integration, `ClientSynchronizationTests.ProjectionMatchesServerForReadOverrides`; `SyncCommandApiTests.EveryCommandTypeIsHandled` gets the new command; `SyncCommandExecutorTests.CreateExecutor` gets the new constructor arguments.

### Out of scope

- Read state on the dashboard, in the collection overview, in orders and in the volume picker: the issue names the grid and the volume page.
- Setting the read state of several volumes at once.
- Periodic pulls: other open clients see a change with their next pull, as for every other entity.

### Open questions

_None._

### Notes

- Both dependencies (#31, #21) are closed, and their results are in the code. `VolumeReadOverride` exists only in the concept so far.
- `ProgressVolumes` and `ListStatus` are stored as AniList returns them; only the resolver interprets them. The changed rules therefore need no migration and no new synchronization.

### Revision

| Answer of the maintainer | Addressed in |
|---|---|
| 1. Users override only their own read state; the server rejects a command for somebody else | Handler step 1, buttons only for the signed-in user, concept 7.2, `VolumeReadOverrideApiTests` |
| 2. "Currently reading" is a book icon together with the avatar, set apart from the readers | `VolumeTile`, icon `Reading`, concept 10, `VolumeTileTests` |
| 3. The change feed carries users with ID, display name and avatar only; the concept changes in the same pull request | `UserDto`, `ChangeFeedService`, concept 9, `ChangeFeedApiTests`. Besides these three values a user only has the fields every entity in the feed has (`version`, `isDeleted`) |
| 4. Volume 0 is read only from progress 1; `REPEATING` counts as completely read | Rules 2 and 3 of `ReadStateResolver`, concept 7.2, `ReadStateResolverTests`. Both were follow-up candidates in `01-planner.md` and are now part of #32 |
| Announced without objection: letter for a missing avatar; every user is listed | `UserAvatar`, `VolumeReadStateSection` |

### Follow-up candidates

_None._

## #111

### Goal

A user with a linked AniList account can synchronize the reading progress on `/settings` at once instead of waiting for the hourly run. The new progress is in the app right afterwards, and every failure says what happened and, where the server knows it, how long to wait.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A user can start a sync on `/settings`, and changes on AniList are in the app afterwards | Button in `AniListLinkSection`; `ReadingProgressClient` pulls after `204` | `AniListLinkSectionTests.SyncLoadsNewProgress`; `ReadingProgressClientTests.SuccessPullsChanges`; the server side is covered by the existing `ReadingProgressApiTests.ProgressReachesClient` |
| Every failure of the endpoint shows a matching message | `ProgressSyncStatus` and one text per status | `ReadingProgressClientTests.FailureIsReported`; `AniListLinkSectionTests.FailureOfSyncIsReported` for `409`, `429`, `503`, `502`, other statuses and no answer |
| Button only while linked and not expired (scope) | `AniListLinkSection.razor` | `SyncIsOnlyOfferedForUsableLink` |
| Locked while a sync runs (scope) | `_isBusy` disables the `fieldset` | `RunningSyncLocksButtons`, `DoubleTapOnSyncStartsOnce` |
| English only, formatted, no warnings, tests pass | Whole run | Final check of the reviewer |
| All new UI texts in `en` and `de` | Resource keys below | `SharedResourcesTests` (existing key comparison, plus `EveryProgressSyncStatusHasText`) |

### Approach

Only the client changes; the endpoint already behaves as the issue describes.

- `src/Tsundoku.Client/Features/Progress/ReadingProgressClient.cs`, registered in `Program.cs` and `ClientTestContext`: `Task<ProgressSyncResult> SyncAsync()` sends `POST api/anilist/sync` and calls `SyncService.PullAsync()` after `204`. The pull is in the client because components must not inject `SyncService` (`DataAccessConventionTests`), and because it then also runs if the user has left the page. `SystemSettingsClient` works the same way.
- `ProgressSyncResult.cs` (`Status`, `RetryAfter`) and `ProgressSyncStatus.cs` in the same folder:

  | Answer | Status |
  |---|---|
  | `204`, pull succeeded | `Synchronized` |
  | `204`, pull failed | `NotLoaded` |
  | `409` | `NotLinked` |
  | `429` with `Retry-After` | `TooRecent` |
  | `503` with `Retry-After` | `RateLimited` |
  | `502` | `AniListFailed` |
  | anything else, no answer, timeout | `Failed` |

  `429` and `503` without `Retry-After` do not come from the endpoint and are `Failed`, as in `AniListSearchClient`. The endpoint sends the header in seconds. A `401` already redirects to the sign-in (`UnauthorizedRedirectHandler`). The `HttpClient` keeps its default timeout of 100 seconds, which is above the 90 seconds of the server.
- `src/Tsundoku.Client/Features/Settings/AniListLinkSection.razor(.cs)`:
  - Button in the action row of the linked account, if `IsExpired(account)` is false and no confirmation is open. It does not depend on `IsConfigured`: the server synchronizes with the stored token and does not need the API client.
  - `SyncAsync()` follows `LinkAsync`: it checks `CanInteract` and `IsLocked`, sets `_isBusy` and clears the message. `_isBusy` disables the whole section, so the account cannot be unlinked during a sync. While it runs, a `role="status"` text says that it can take up to 90 seconds.
  - Afterwards it shows the text of the status, with the seconds rounded up for `TooRecent` and `RateLimited`. `Synchronized` uses the success style, everything else the error style; the condition that now only knows `LinkedMessage` is extended. `_message` is already part of `GetControls()`, so the buttons are locked for a moment when a message moves them.
  - After `NotLinked` it discards `_link` and loads it again, so the section shows the current state: expired, unlinked or linked with another account. If loading fails, the existing error with "Try again" appears. The message stays visible and is worded to fit each of these states. It also has to make sense alone, because `IsExpired` uses the clock of the device and can still regard a link as valid that the server has just marked as expired.
  - Offline, the existing notice is shown and the button is disabled like the others.

### Data and migrations

_None._

### Localization and configuration

| Key | `en` | `de` |
|---|---|---|
| `AniListLink.Sync` | Sync reading progress | Lesefortschritt synchronisieren |
| `AniListLink.Syncing` | Your reading progress is being synchronized. This can take up to 90 seconds. | Dein Lesefortschritt wird synchronisiert. Das kann bis zu 90 Sekunden dauern. |
| `AniListLink.Sync.Synchronized` | Your reading progress is up to date. | Dein Lesefortschritt ist auf dem neuesten Stand. |
| `AniListLink.Sync.NotLoaded` | Your reading progress was synchronized, but the app could not load it. Reload the app to see it. | Dein Lesefortschritt wurde synchronisiert, konnte aber nicht in die App geladen werden. Lade die App neu, um ihn zu sehen. |
| `AniListLink.Sync.NotLinked` | The link to AniList can no longer be used, so nothing was synchronized. Check the link and link your account again if necessary. | Die Verknüpfung mit AniList kann nicht mehr verwendet werden, daher wurde nichts synchronisiert. Prüfe die Verknüpfung und verknüpfe dein Konto bei Bedarf erneut. |
| `AniListLink.Sync.TooRecent` | The last synchronization was less than a minute ago. Try again in {0} s. | Die letzte Synchronisierung ist weniger als eine Minute her. Versuche es in {0} s erneut. |
| `AniListLink.Sync.RateLimited` | AniList is currently limiting requests. Try again in {0} s. | AniList begrenzt gerade die Anfragen. Versuche es in {0} s erneut. |
| `AniListLink.Sync.AniListFailed` | AniList did not provide your reading progress. Please try again later. | AniList hat deinen Lesefortschritt nicht geliefert. Bitte versuche es später erneut. |
| `AniListLink.Sync.Failed` | Your reading progress could not be synchronized. Please try again. | Dein Lesefortschritt konnte nicht synchronisiert werden. Bitte versuche es erneut. |

The unit "s" avoids a singular form for one second. No new settings.

### Concept and documentation

- `docs/concept.md` 8.1: replace "So far this is only an endpoint without a button in the app." with the button on `/settings` and the pull after a success.
- 9: add the manual progress sync to the online-only features.
- 10, `/settings`: the button, when it is shown, the lock and the messages with the waiting time.
- `docs/architecture.md`, "Progress sync": `ReadingProgressClient` and its pull.
- `docs/anilist.md`, "Link an account": the button, also as the way to get the progress right after linking or after adding a series.

### Tests

All in `tests/Tsundoku.Client.Tests`:

- `Features/Progress/ReadingProgressClientTests`: `SuccessPullsChanges` (the pull follows the `POST`, the progress is in the store), `FailedPullIsReported`, `FailureIsReported` (theory over the table above, with the waiting time), `MissingAnswerFails` (connection error and timeout), and no pull after a failure.
- `Features/Settings/AniListLinkSectionTests`: the tests named above; `NotLinkedShowsCurrentState` (expired, unlinked, loading fails); `NextActionRemovesMessageOfSync`; `LeavingPageStillLoadsProgress`; the button is disabled while offline. These existing tests assert the exact list of buttons of a usable link and get the new one: `LinkedAccountIsShown`, `ExpiredLinkIsReported` (only its case that has not expired), `LinkedAccountWithoutApiClientCanOnlyBeUnlinked`, `ControlsAreDisabledWhileOffline`, `UnlinkAsksForConfirmation`, `CancelRemovesFailureOfUnlink`. `LinkedAccountWithoutApiClientCanOnlyBeUnlinked` also needs another name, because such an account can now be synchronized as well.
- `Localization/SharedResourcesTests.EveryProgressSyncStatusHasText`: the keys are built from the enum, so the check of literal keys does not find them.

No new server tests: `ReadingProgressApiTests` already covers `204`, `409`, `429`, `502` and `503` with `Retry-After`.

### Out of scope

- An automatic sync right after linking, and a countdown of the waiting time: the issue asks for a button and a message.
- "Force sync" of the collection, which section 10 lists separately for `/settings`.

### Open questions

_None._

### Notes

- #31 is closed; #32 is implemented first in this run. The client tests can assert the store; only the visible effect in the grid needs #32.
- A sync that failed with `502` or `503` counts for the limit of one per minute (`ReadingProgressSyncThrottle.TryStart` runs before the request), so an immediate retry shows the waiting time of `429`.

### Revision

No answer concerned #111; the section is unchanged.

### Follow-up candidates

_None._

## Whole run

- Order: #32, then #111. Both change `AniListLinkClient`, `AniListLinkSection` or their tests, `Program.cs`, `ClientTestContext`, the resources and the same sections of the concept.
- Chromium check from `00-lead.md`, at phone and desktop width, in German and English, against a stubbed API; scripts and screenshots stay outside of the repository:
  - `/series/{id}`: tiles with no, one and several readers, with a user who is currently reading, with and without avatar image, selected, light and dark theme.
  - `/volumes/{id}`: user list with a long name and the three buttons.
  - `/settings`: three buttons in the action row with the long German labels, the running sync, and each message.
- Docker is not available here (`docker info` fails), so the integration tests named above only run in CI.
- Nothing was built or executed for this plan; its statements come from reading the issues, the documents and the code. Since `eb57463`, the commit `01-planner.md` was derived from, only files below `squad/work/` have changed.
