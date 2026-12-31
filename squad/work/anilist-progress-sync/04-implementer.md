Role: implementer
Commit: 2287b75623e4d824251583580ea420a4411320fa
Verdict: done

# #31

## Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Progress/`, `Features/Sync/SyncChangesResponse.cs` | `ReadingListStatus`, `ReadingProgressDto`, list `ReadingProgress` in the feed | Entity in the change feed |
| `src/Tsundoku.Data`: `Entities/ReadingProgress.cs`, `Configurations/ReadingProgressConfiguration.cs`, `TsundokuDbContext.cs`, migration `20261231212203_AddReadingProgress` | Entity, filtered unique index, table with change sequence trigger | Entity, migration |
| `src/Tsundoku.Data/Versioning/ChangeSequenceDbContextExtensions.cs` | `ExecuteWithChangeSequenceLockAsync`: transaction that takes the lock first and is repeated after a deadlock (three attempts) | Note 1 of the plan review |
| `src/Tsundoku.Server/Features/Sync/`, `src/Tsundoku.Client/Features/Sync/` | Progress of all users in the feed, the cursor and the store (`GetReadingProgress`) | Changes appear in the app |
| `src/Tsundoku.Server/Features/AniList/`: `AniListClient.cs`, `AniListQueries.cs`, `AniListException.cs`, `AniListListEntry.cs`, `AniListListEntryMapper.cs`, `AniListEndpoints.cs`, `Protocol/` | `GetMediaListAsync` in chunks of 500, `IsTokenInvalid`, incomplete answers are failures (note 2) | Upsert of the progress, HTTP 401 |
| `src/Tsundoku.Server/Features/AniList/AniListLinkService.cs` | Unlinking and linking another account delete the progress of the user; both run with the lock and are repeated after a deadlock | Maintainer answer Q1 |
| `src/Tsundoku.Server/Features/Progress/`, `Program.cs`, `ApiExtensions.cs` | Sync service, gate, throttle, hourly background service, `POST /api/anilist/sync` | Hourly sync, manual sync, throttle, rate limits, expired link |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `.de.resx` | `AniListLink.UnlinkQuestion` as planned | Maintainer answer Q1 |
| `docs/concept.md` (6.1, 6.2, 8.1, 9, 10), `docs/architecture.md`, `docs/anilist.md`, `docs/operations.md` | As planned; also step 3 of *Account linking* (note 6) and the confirmation on `/settings` in concept 10 | Documentation |

Notes of the plan review:

1. A deadlock leads to a repetition in the sync, in `UnlinkAsync` and in `CompleteAsync`. After three deadlocks in a row the exception is passed on. If PostgreSQL aborts the other writer instead, that request still fails; see *Follow-up candidates*.
2. Missing `lists`, `entries`, `hasNextChunk`, a `null` list or entry, and an empty chunk that announces another one are failures.
3. `SimultaneousSyncsRunOneAfterAnother`.
4. Both tests assert that the progress of a second user stays; in `UnlinkDeletesProgress` this user has linked the same AniList account.
5. A sync whose account was unlinked or replaced in the meantime returns `NotLinked` (`409`). `ReadingProgressSyncThrottle.TryStart` checks and records under one lock.
6. Done, see the table.

## Deviations from the plan

- Additional small types: `ReadingProgressSyncGate` (holds the semaphore), `ReadingProgressSyncAccount`, `AniListListEntryMapper`, `ChangeSequenceDbContextExtensions`.
- A token that cannot be decrypted is found before the throttle, so it does not count as an attempt, like every request without a usable link.
- A manual sync that ends with `409` because AniList rejected the token has reached AniList and counts for the throttle. After linking again within the same minute the endpoint answers `429` for the remaining seconds. This follows the plan ("also of a failed one") and is stated here because it is visible.

## Tests

The production code was written before the tests ran; the new tests were checked by the mutations listed under *Checks run*.

- `tests/Tsundoku.Server.Tests`
  - New: `Features/Progress/ReadingProgressSyncThrottleTests`, `ReadingProgressSyncServiceTests`, `ReadingProgressBackgroundServiceTests`, `ReadingProgressApiTests` with the tests named in the plan, plus `SimultaneousAttemptsStartOnce`, `MissingLinkIsReported` and `SimultaneousSyncsRunOneAfterAnother`; base class `ReadingProgressTestBase`; `Infrastructure/CompetingUserUpdate` (causes a deadlock).
  - `AniListClientTests`: the five tests of the plan and `EmptyMediaListIsReturned`.
  - `AniListLinkApiTests`: `UnlinkDeletesProgress`, `LinkingOtherAccountDeletesProgress`, `RenewingLinkKeepsProgress`. `AniListLinkServiceTests`: `LinkIsRepeatedAfterDeadlock`.
  - `TsundokuDbContextTests.ReadingProgressIndexIsUniqueAndFiltered`, `ChangeFeedApiTests.ReadingProgressMovesCursor`; `UsersAndCoverImagesAreNotReturned` and `CursorIsKeptWithoutChanges` extended.
  - `TsundokuApplicationFactory` removes the background service unless `IsProgressSyncEnabled` is set.
- `tests/Tsundoku.Client.Tests`: `CollectionStoreTests.ReadingProgressIsAddedReplacedAndHidden`; `AniListLinkSectionTests.UnlinkAsksForConfirmation` also expects the sentence about the reading progress.

## Checks run

- `dotnet tool run reihitsu-format --force -- src tests`: 0 files changed. `--check`: "0 of 516 file(s) need formatting".
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"` in the repository: server 349 passed, client 951 passed, none failed.
- Docker is not available, so no integration test ran from the repository itself.
- **Integration tests from an uncommitted copy outside the repository**, against PostgreSQL 16 of the sandbox (the committed fixture uses the image `postgres:19`). Only `PostgreSqlFixture.cs` was replaced in the copy; it was built without analyzers. `--filter "Category=Integration"`, two runs with the same result: 258 passed, 10 failed. The 10 failures need Docker: `PostgreSqlContainerTests.ContainerExecutesQueries` and 9 cases of `Deployment.ContainerImageTests`. CI has to run them.
- In the same copy, each of these changes to the production code made the named tests fail:
  - no gate: `SimultaneousSyncsRunOneAfterAnother`, `ManualSyncIsLimitedInTime`
  - no repetition after a deadlock: `LinkIsRepeatedAfterDeadlock`
  - `SyncedAt` not updated: `ChangedProgressIsStored`
  - progress of all users deleted: `UnlinkDeletesProgress`, `LinkingOtherAccountDeletesProgress`
  - expiry without comparing the token: `NewLinkSurvivesRejectedOldToken`
  - run continues after a rate limit: `RateLimitEndsRun`
- Migration applied, reverted to `AddAniListAccount` and applied again on PostgreSQL 16 without errors.
- **Not checked:** the query against the real AniList with a genuine token.
- **Layout** of the unlink confirmation on `/settings` in Chromium with a published client and a stubbed API: 390 x 844 and 1280 x 900, German and English, each with a valid link, an expired link and an account name of 54 characters without spaces. Screenshots looked at: the text wraps inside the card, nothing overflows or overlaps, no horizontal scrolling, no console errors; unlinking sends one `DELETE` and then offers the link. On the German phone layout the two buttons stand below each other, because their labels do not fit side by side; both can be scrolled fully into view above the navigation. The labels were not changed.

## Repairs

_N/A._

## Follow-up candidates

- The writers of `AppUser` that do not take the change sequence lock first (`AccountApiEndpoints.UpdateCultureAsync`, `UserProvisioningService`) can still be the side PostgreSQL aborts in a deadlock with a sync, a link or an unlink; the request then fails with `500`. `ExecuteWithChangeSequenceLockAsync` could be used there too. Already listed in `00-lead.md`.
