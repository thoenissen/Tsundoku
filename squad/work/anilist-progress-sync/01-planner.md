Role: planner
Commit: fe0da1f933a28a582334bf88b5d747951a9d7e59
Verdict: open questions

The plan is written on the recommended answers of both open questions. Parts that depend on one are marked **(Q1)** or **(Q2)**.

# #31

## Goal

Tsundoku knows how far every linked user has read each series of the collection. The server reads the AniList manga list of every linked user once per hour and on request, stores volumes, chapters and list status per user, and returns them with the change feed, so the app holds them like the rest of the collection. If AniList no longer accepts a token, the settings page shows the link as expired and offers to link again. No page displays the progress yet; that is #32.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Changes on AniList appear in the app after the next sync | `ReadingProgressSyncService` writes the difference, `ChangeFeedService` returns it, `CollectionStore` takes it over; `ReadingProgressBackgroundService` runs hourly | `ReadingProgressSyncServiceTests.ChangedProgressIsStored`, `ReadingProgressBackgroundServiceTests.ProgressIsSynchronizedHourly`, `ReadingProgressApiTests.ProgressReachesClient`, `CollectionStoreTests` (reading progress) |
| Manual sync works and is throttled | `POST /api/anilist/sync`, `ReadingProgressSyncThrottle` | `ReadingProgressApiTests.ProgressReachesClient`, `ReadingProgressApiTests.SecondManualSyncIsThrottled`, `ReadingProgressSyncThrottleTests` |
| Scope: on HTTP 401 the link is marked as expired | `AniListException.IsTokenInvalid`, `ReadingProgressSyncService` | `AniListClientTests.RejectedTokenIsReported`, `ReadingProgressSyncServiceTests.RejectedTokenExpiresLink` |
| Scope: respect rate limits | Existing handlers of `AniListClient`, one sync at a time, a background run ends when AniList limits the rate | `ReadingProgressBackgroundServiceTests.RateLimitEndsRun` |
| Scope: entity, migration, change feed | `ReadingProgress`, `AddReadingProgress`, `SyncChangesResponse.ReadingProgress` | `TsundokuDbContextTests`, `ChangeFeedApiTests` |
| Everything in English | All files; German only in `*.de.resx` | Review |
| Formatted, no warnings, tests added and passing | Final commands of `AGENTS.md` | CI |

## Approach

### Shared (`src/Tsundoku.Shared/Features/Progress`)

- `ReadingListStatus`: `Current`, `Planning`, `Completed`, `Dropped`, `Paused`, `Repeating`, serialized by name like `PublicationStatus`.
- `ReadingProgressDto : SyncEntityDto`: `UserId`, `AniListMediaId`, `ProgressVolumes`, `ProgressChapters`, `ListStatus` (nullable). `SyncedAt` stays on the server, because no client needs it.
- `SyncChangesResponse`: new required list `ReadingProgress`.

### Data (`src/Tsundoku.Data`)

- `Entities/ReadingProgress`, `Configurations/ReadingProgressConfiguration`, `TsundokuDbContext.ReadingProgress`. See *Data and migrations*.

### AniList client (`src/Tsundoku.Server/Features/AniList`)

- `AniListQueries.MediaList`:

  ```graphql
  query ($userId: Int, $chunk: Int, $perChunk: Int) {
    MediaListCollection(userId: $userId, type: MANGA, sort: [MEDIA_ID], chunk: $chunk, perChunk: $perChunk) {
      hasNextChunk
      lists { entries { mediaId status progress progressVolumes } }
    }
  }
  ```

- `AniListClient.GetMediaListAsync(int userId, string accessToken, CancellationToken)` returns `IReadOnlyList<AniListListEntry>` (new public class: media ID, volumes, chapters, status). It requests chunks of 500 one after another until `hasNextChunk` is false or a chunk is empty.
  - Entries are merged by media ID, because an entry in a custom list can occur in several lists. All lists are read, because an entry can be hidden from the status lists and then occurs only in a custom one.
  - Missing progress counts as 0. A missing or unknown status becomes `null`, as `AniListMediaMapper` does for the publication status.
  - A missing `MediaListCollection` or `lists` is a failure, never an empty list: an empty list deletes the progress of the user.
  - The whole list is one request per 500 entries (about 36 KB, measured). The alternative, `Page { mediaList(mediaId_in: ...) }`, needs one request per 50 series and was rejected because of the rate limit.
- New protocol types in `Protocol/` for this response and for `errors[].message` (`AniListResponse<TData>.Errors`).
- `AniListException.IsTokenInvalid`, set in `ReadDataAsync` for `401`, and for `400` if an error message is `Invalid token` (ignoring case). Any other `400` must not set it, because it means a faulty query and would expire every link. A `400` with an unreadable body is an ordinary failure. See *Notes* for why `401` alone is not enough.
- `AniListEndpoints.CreateFailureResponse` becomes `internal`, so the new endpoint maps failures in the same way.

### Progress (`src/Tsundoku.Server/Features/Progress`, new feature folder)

The folder is not called `ReadingProgress`, because the namespace would hide the entity.

- `ReadingProgressSyncService` (scoped). Both entry points share one path:
  - `SyncAsync(Guid userId, CancellationToken)` for the background service.
  - `SyncManuallyAsync(Guid userId, CancellationToken)` additionally applies the throttle and a total limit of 90 seconds (`TimeProvider`), which stays below the 100 seconds a proxy has to allow. Exceeding it is an `AniListException`.
  - Result `ReadingProgressSyncResult` with `ReadingProgressSyncStatus`: `Synchronized`, `UserNotFound`, `NotLinked` (no account, or expired), `Throttled` with the time to wait. Other failures of AniList stay `AniListException`.

  Steps:
  1. Read the user without tracking. Without a token, or with `AniListTokenExpiresAt` in the past: `NotLinked`, without a request to AniList.
  2. Decrypt the token with `AniListLinkService.TokenProtectorPurpose`. If that fails (`CryptographicException`), log a warning with the user ID and mark the link as expired: only linking again helps.
  3. Request the list outside of any transaction. If one chunk fails, nothing is changed.
  4. In one transaction, call `Database.AcquireChangeSequenceLockAsync()` first, then read the user again and stop without a change if the account was unlinked or replaced (`AniListUserId`) in the meantime. Read the media IDs of the series that are not deleted and the progress of the user, apply the difference and save once.
- Difference, with "relevant" meaning on the list and in the collection:
  - relevant and not stored: add;
  - relevant and different: update values and `SyncedAt`;
  - relevant and equal: **no write**. Otherwise every sync would create a new version and a feed entry for every series and user every hour;
  - stored and not relevant (removed from the AniList list, or series deleted): `Remove`, which becomes a tombstone.
- Marking the link as expired sets `AniListTokenExpiresAt` to the current time, in a transaction with the same lock and only if the stored encrypted token is still the one that was used, so a new link made in the meantime survives. `GET /api/anilist/link` and the settings page then show the existing "expired" state, and later runs skip the user. No new column is needed. The progress stays.
- `ReadingProgressSyncThrottle` (singleton, `TimeProvider`): one manual sync per user and **60 seconds**, counted from the start of an attempt, also of a failed one, since it reached AniList. A request without a usable link is not counted, so a user can sync right after linking. It is kept in memory like `AniListRateLimiter`. The rate limiting middleware of ASP.NET Core was rejected: it does not use `TimeProvider`, and it would also count requests without a link.
- One sync at a time for the whole server (`SemaphoreSlim` in a singleton, taken per user, not per run), so an older list cannot overwrite a newer one. A manual sync waits for at most the user being processed; both share the AniList rate limit anyway. The 90 seconds include this wait.
- `ReadingProgressBackgroundService : BackgroundService`: one run at startup, then every hour with `PeriodicTimer(TimeSpan.FromHours(1), timeProvider)`.
  - A run reads the IDs of the users with a token that has not expired and synchronizes them one after another, each in its own scope.
  - A failure of one user is logged with the user ID and does not affect the others. An `AniListException` with `RetryAfter` ends the run, because the limit applies to the whole server; the next run is an hour later.
  - No exception except the cancellation at shutdown may leave the loop, because it would stop the host. This includes an unreachable database.
- `ReadingProgressEndpoints`: `POST /api/anilist/sync` for the signed-in user:

  | Answer | Meaning |
  |---|---|
  | `204` | Synchronized; the client gets the changes with the next pull |
  | `401` | The user no longer exists |
  | `409` | No account linked, or the link has expired (also if this sync has discovered it) |
  | `429` with `Retry-After` | Throttled |
  | `503` with `Retry-After`, `502` | AniList limits the rate, any other failure of AniList |

- `ReadingProgressExtensions.AddTsundokuReadingProgress()` registers everything and is called in `Program.cs`; `ApiExtensions.MapTsundokuApi` maps the endpoint. Keep it out of `AddTsundokuAniList()`, so existing tests that host only the AniList endpoints do not start the background service.
- `UpdatedBy` needs no code: the user for a manual sync, empty for the background service.

### Unlinking (Q1)

- `AniListLinkService.UnlinkAsync` tombstones the progress of the user together with the link. `CompleteAsync` does the same if the new account has another `AniListUserId`; renewing the link to the same account keeps the progress.
- Both now read and change progress, so their database part runs in a transaction that first takes the change sequence lock. In `CompleteAsync` it still starts only after all requests to AniList.

### Change feed and client

- `ChangeFeedService`, `SyncDtoMapper`: progress of **all** users, included in the cursor. Concept 10 shows the read state of every user in the volume grid, so filtering by user would be wrong.
- `CollectionState`, `CollectionStore`: dictionary, `Upsert` and `GetReadingProgress()` (not deleted, all users). `CommandProjection` stays unchanged, as no command changes progress.

## Data and migrations

Entity `ReadingProgress : EntityBase`, table `reading_progress`:

| Property | Type |
|---|---|
| `UserId` | `Guid`, foreign key to `AppUser` |
| `AniListMediaId` | `int`, no foreign key |
| `ProgressVolumes`, `ProgressChapters` | `int` |
| `ListStatus` | `ReadingListStatus?`, text, at most 20 characters |
| `SyncedAt` | `DateTimeOffset` |

- Unique index on (`UserId`, `AniListMediaId`) with the filter `NOT is_deleted`, as for `Series.AniListMediaId`. An entry that returns to the list gets a new row.
- Migration `AddReadingProgress` with `migrationBuilder.CreateChangeSequenceTrigger("reading_progress")` in `Up` and `DropChangeSequenceTrigger` in `Down`. Run `reihitsu-format` over it.

## Localization and configuration

- No new keys and no settings. The interval, the throttle and the time limit are constants.
- **(Q1)** `AniListLink.UnlinkQuestion` changes in both languages:
  - en: `Unlink the AniList account "{0}"? This also removes your reading progress from Tsundoku. You can link it again at any time.`
  - de: `Verknüpfung mit dem AniList-Konto „{0}“ aufheben? Dabei wird auch dein Lesefortschritt aus Tsundoku entfernt. Du kannst das Konto jederzeit erneut verknüpfen.`

  This changes a page, so the layout check recorded in `00-lead.md` applies to the confirmation on `/settings`.

## Concept and documentation

- `docs/concept.md`
  - 6.1: add reading progress to the entities whose readers and writers take the lock first.
  - 6.2: values of `ListStatus` and that it is optional; unique per user and medium, ignoring tombstones; only media of the collection are stored; `SyncedAt` is the time of the sync that last changed the progress, because an unchanged entry is not written.
  - 8.1: hourly run and run at startup, what is added, updated and deleted, `POST /api/anilist/sync` with its answers and the throttle of 60 seconds, a rejected token (`401`, or `400` with `Invalid token`) marks the link as expired and keeps the progress, a run ends when AniList limits the rate. **(Q1)** Unlinking and linking another account delete the progress.
  - 9: the feed contains the reading progress of all users.
- `docs/architecture.md`: new subsection *Progress sync* below *AniList* (components, order of steps, single sync at a time, why unchanged entries are not written); add progress to *Path of a pull*.
- `docs/anilist.md`: progress is read hourly, for series of the collection; a series added later gets its progress with the next sync; **(Q1)** unlinking removes it.
- `docs/operations.md`, reverse proxy: the 100 seconds also apply to the manual sync.

## Tests

Tests that need the database carry `Category=Integration` and run in CI only.

**`tests/Tsundoku.Server.Tests`**

- `Infrastructure/TsundokuApplicationFactory`: remove the hosted service `ReadingProgressBackgroundService` unless a new property enables it. Otherwise its run at startup races with every test that links an account.
- `Data/TsundokuDbContextTests`: `ReadingProgressIndexIsUniqueAndFiltered`. The existing model tests cover the migration, versioning, soft delete and the enum as text; the existing integration test covers the trigger.
- `Features/AniList/AniListClientTests`
  - `GetMediaListReturnsMappedEntries`: every status, unknown and missing status, missing progress; the request carries the token, the user ID and `MANGA`.
  - `MediaListIsReadInChunks`: second chunk requested and merged.
  - `EntryOfSeveralListsIsReturnedOnce`.
  - `MissingMediaListIsReported`: no collection and no lists are failures.
  - `RejectedTokenIsReported`: `401`, and `400` with `Invalid token`, set `IsTokenInvalid`; another `400`, a `400` without JSON and `500` do not.
- `Features/Progress/ReadingProgressSyncThrottleTests` (no database): second attempt within 60 seconds is refused with the remaining time, allowed afterwards, users are independent.
- `Features/Progress/ReadingProgressSyncServiceTests` (integration, set up like `AniListLinkServiceTests` with `TimerRecordingTimeProvider`)
  - `ProgressOfCollectionIsStored`: only media with a series that is not deleted.
  - `ChangedProgressIsStored`: two syncs with different answers; new values, version 2, new `SyncedAt`.
  - `UnchangedProgressIsNotWritten`: version, change sequence and `SyncedAt` stay.
  - `RemovedEntryIsDeleted` and `ProgressOfDeletedSeriesIsDeleted`: tombstones; a returning entry can be stored again.
  - `UsersHaveOwnProgress`: also with the same AniList account.
  - `RejectedTokenExpiresLink`: expiry is now, progress stays, the next sync sends no request.
  - `UndecryptableTokenExpiresLink`.
  - `FailureKeepsProgress`: failure of the second chunk changes neither progress nor link.
  - `AccountUnlinkedDuringSyncStoresNothing` and `NewLinkSurvivesRejectedOldToken`: answer held back while the link changes.
  - `ManualSyncIsLimitedInTime`: failure after 90 seconds.
- `Features/Progress/ReadingProgressBackgroundServiceTests` (integration)
  - `ProgressIsSynchronizedHourly`: run at startup, none before the hour has passed, one after it.
  - `FailedUserDoesNotAffectOthers`, `RateLimitEndsRun`, `ExpiredLinksAreSkipped`.
  - `UnreachableDatabaseDoesNotStopService`.
  - `ServiceIsStartedByApplication`: whole application with the service enabled.
- `Features/Progress/ReadingProgressApiTests` (integration, whole application, stubs like `AniListLinkApiTests`)
  - `ProgressReachesClient`: `204`, then `/api/sync/changes` returns the progress to this and to another user; `UpdatedBy` is the user.
  - `SecondManualSyncIsThrottled`: `429` with `Retry-After`, no second request to AniList, another user is not affected.
  - `SyncWithoutLinkIsRefused`: `409`, not throttled afterwards.
  - `RejectedTokenIsShownAsExpired`: `409`, and `GET /api/anilist/link` returns an expiry that is not in the future.
  - `FailureOfAniListIsReported`: `502`, and `503` with `Retry-After`.
  - `AnonymousSyncIsRefused`: `401`.
  - The access token does not occur in any log entry or response of these tests.
- `Features/AniList/AniListLinkApiTests` **(Q1)**: `UnlinkDeletesProgress`, `LinkingOtherAccountDeletesProgress`, `RenewingLinkKeepsProgress`.
- `Features/Sync/ChangeFeedApiTests`: `ReadingProgressMovesCursor`; add `readingProgress` to the expected property names in `UsersAndCoverImagesAreNotReturned`.

**`tests/Tsundoku.Client.Tests`**

- `Features/Sync/SyncTestData`: factory for progress; extend `CreateChangesInTimeZone`.
- `Features/Sync/CollectionStoreTests`: `ReadingProgressIsAddedReplacedAndHidden`: added, replaced by a later pull, hidden as tombstone, returned for all users.

## Out of scope

- Resolving and displaying the read state, and manual overrides: #32.
- Notification when a token is rejected or about to expire: #47.
- General rate limiting of the API: #48. This plan throttles only the manual sync.
- Automatic pulls of the client: #40. Until then the app gets new progress when it is loaded and after a command.
- A button for the manual sync and a sync right after linking: Q2.

## Open questions

**Q1: What happens to the stored reading progress when a user unlinks AniList or links another account?** The issue and the concept do not say.

- **A (recommended): delete it.** Unlinking removes the progress and the confirmation says so; linking another account removes the progress of the old one. Linking the same account again restores it with the next sync. No outdated progress stays visible to the other users.
- **B: keep it.** The user keeps the last known state, but it never changes again until an account is linked. After linking another account, the old progress stays until the next sync, up to an hour.

In both cases an expired link keeps the progress, so a user does not lose the read state only because the yearly renewal is due.

**Q2: How does a user trigger the manual sync?** The issue asks for the endpoint only and carries the label `server`. No open issue contains a button, so without one nobody can use the manual sync in the app, and after linking it takes up to an hour until the first progress arrives.

- **A (recommended): endpoint only, as the issue says**, and a follow-up issue for the button. The progress is not visible before #32, so a button would have no visible effect yet.
- **B: add "Sync now" to the AniList section of `/settings` in this run**, with messages for success, waiting time, failure and an expired link in both languages. After a success the app pulls the changes. This goes beyond the issue.
- **C: A, and additionally start a sync automatically after linking.** The first progress arrives within seconds without a button. This goes beyond the issue as well.

## Notes

- **AniList reports an invalid token with `400`, not `401`.** Checked on 2026-12-31 with two invented tokens against `https://graphql.anilist.co`: `HTTP 400`, `{"data":null,"errors":[{"message":"Invalid token","status":400}]}`. The answer for a genuine token that has expired or was revoked could not be checked. The plan handles both, otherwise the link might never be marked as expired. A faulty query is also answered with `400`, with another message.
- The query was checked against AniList with public lists: `chunk` and `perChunk: 500` work, `hasNextChunk` ends correctly, chunks are sorted by media ID across chunk borders, and an empty chunk returns empty lists. An unknown user is answered with `404`. No list with custom lists was among them, so the merge by media ID relies on the schema.
- AniList currently allows 30 requests per minute (`X-RateLimit-Limit: 30`). One user with up to 500 entries needs one request per sync.
- `SyncedAt` is in the concept without a definition. The plan defines it as the last sync that changed the entry; updating it on every sync would resend all progress to every client every hour.
- #30 and #15 are closed and their code is on the branch.
- Docker is not available in the sandbox, so the integration tests named above cannot run there. CI has to prove them.

## Revision

_N/A._

## Follow-up candidates

- Button for the manual sync on `/settings`, unless Q2 is answered with B: the endpoint `POST /api/anilist/sync` has no caller in the app, and no open issue covers one. Concept 8.1 says that users can trigger a manual sync, and concept 10 lists "force sync" for `/settings`.
