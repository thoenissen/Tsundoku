Role: plan-reviewer
Commit: 43f59fb8f516e0cb3327f6c0826ed4911359a3b3
Verdict: approve

# #31

Reviewed plan: `02-planner.md`.

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Unlinking and linking another account; marking the link as expired | These transactions take the change sequence lock first and then update `AppUser`. The other writers of `AppUser` save without taking the lock first. If both change the same user at the same time, PostgreSQL reports a deadlock instead of the version conflict of today. `CompleteAsync` only catches `DbUpdateConcurrencyException`, so the callback could answer `500` instead of redirecting with `Failed`. Either side can be the one that is aborted. The window is a few milliseconds per user, so this does not block. | Plain writers: `AccountApiEndpoints.cs:80` (language), `UserProvisioningService.UpdateUserAsync` (sign-in). Reproduced with a local PostgreSQL 16 and an equivalent trigger: `pg_advisory_xact_lock` then `UPDATE` in one session, a plain `UPDATE` of the same row in the other gives `deadlock detected`, because the row is locked before the `BEFORE UPDATE` trigger waits for the lock. | Let `CompleteAsync` report this failure as `Failed` as well, and make sure that the sync only logs it in the background. Decide the handling for the manual sync and `UnlinkAsync` knowingly. |
| 2 | note | AniList client | The plan treats a missing collection or missing `lists` as failure, because an incomplete list deletes progress. Two other incomplete answers are not covered: a list whose `entries` are `null`, and an empty chunk with `hasNextChunk: true`, which ends the reading as if the list were complete. The progress would be deleted until the next complete sync. | Plan: "until `hasNextChunk` is false or a chunk is empty", "A missing `MediaListCollection` or `lists` is a failure" | Treat missing `entries` as failure too, and an empty chunk that announces another one as failure instead of the end. Extend `MissingMediaListIsReported`. |
| 3 | note | Tests | "One sync at a time for the whole server" has no named test, although the plan justifies it with correctness (an older list must not overwrite a newer one). Removing the semaphore would fail no test. | No test in *Tests* runs two syncs at once | Add one to `ReadingProgressSyncServiceTests`: while the answer for the first sync is held back, a second one sends no request. |
| 4 | note | Tests | `UnlinkDeletesProgress` and `LinkingOtherAccountDeletesProgress` do not name the progress of other users. Two users may link the same AniList account, so deleting too much would stay unnoticed. | Concept 6.2; plan describes the tests by name only | Assert in both that the progress of a second user stays, for one of them with the same AniList account. |
| 5 | note | Progress | Two points are left open: which result a sync has that stops because the account was unlinked or replaced in the meantime, and that checking and recording an attempt in `ReadingProgressSyncThrottle` has to be one atomic step, so a double tap does not start two syncs. | Step 4; description of the throttle | `NotLinked` fits an unlinked account. Use one method that checks and records under a lock. |
| 6 | note | Concept and documentation | `docs/architecture.md`, *Account linking*, step 3 describes the database part of `CompleteAsync` and is not in the list of changes. It will lack the lock and the deletion of the progress. | `docs/architecture.md`, "Only then does it access the database, and it saves everything at once" | Update this step as well. |

## Previous findings

_N/A._

## Maintainer questions

_None._

## Checked

- **Coverage:** every scope item and criterion of #31 has a part of the plan and named tests. The issue has no comments. Both answers of the maintainer in `00-lead.md` are in the plan, including the confirmation text in both languages. The layout check for `/settings` is mentioned.
- **Premise, code:** read `AniListClient`, `AniListLinkService`, `AniListLinkEndpoints`, `AniListEndpoints`, `AniListExtensions`, the rate limiter and its handler, `ChangeFeedService`, `SyncDtoMapper`, `SyncCommandExecutor`, `TsundokuDbContext`, `CollectionStore`, `CollectionState`, `Program.cs` and the test infrastructure. The types and behavior the plan names exist as described. `UpdatedBy` comes from the HTTP context and is empty without one. The migration runs before the hosted services start. `SyncChangesResponse` is created only in `ChangeFeedService` and `SyncTestData`, and both are in the plan.
- **Premise, AniList:** sent the planned query with an invented token: `400` with `Invalid token`. The same query for an unknown list: `404`. A faulty query: `400` with another message. This confirms the distinction of `IsTokenInvalid`. Chunks of a real list and a genuine revoked token were not checked.
- **Dependencies:** #30 and #15 are closed. #32, #40, #47 and #48 are open and cover what the plan leaves to them.
- **Concept:** compared with 6.1, 6.2, 7.2, 8.1, 9, 10 and 11. The definition of `SyncedAt`, the optional `ListStatus`, progress of all users in the feed and the deletion on unlinking are listed as concept changes. None of them changes a domain rule beyond the answers of the maintainer.
- **Conventions:** `EntityBase`, no owned types, soft delete through `Remove`, no `ExecuteUpdate` or `ExecuteDelete`, migration with trigger, feature folder, no new setting or environment variable, token neither logged nor returned, resources in `en` and `de`.
- **Tests:** the named tests assert their criteria and fail without the change, apart from notes 3 and 4. Behavior that needs the database has integration tests; Docker is not available here, so CI has to run them. `TimerRecordingTimeProvider` and the stubs exist. Removing the hosted service in `TsundokuApplicationFactory` covers every test that starts the whole application.
- **Simplicity:** no new dependency. Reuses the expiry column, the rate limit handlers, the failure mapping and the filtered index pattern. Rejected alternatives are reasoned.
- **Open questions:** none are left, and none is decided silently. That the first progress after linking arrives with the next hourly run was part of the question answered with "endpoint only".

## Follow-up candidates

- The writers of `AppUser` outside the AniList link (`AccountApiEndpoints`, `UserProvisioningService`) read and save without taking the change sequence lock first. Once other code takes the lock before it updates the same row, both can deadlock (see finding 1). Taking the lock first there too would remove the cause.
