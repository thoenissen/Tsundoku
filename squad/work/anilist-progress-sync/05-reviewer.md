Role: reviewer
Commit: bd49ac9dd903a3d9b289480fabf9a7b2ad3d9b0b
Verdict: pass

# #31

## Scope

Full review of head `bd49ac9dd903a3d9b289480fabf9a7b2ad3d9b0b` against base `origin/main` (`cefe6011228847cd5d7de01d3b7a1cb46c828701`). The commits after the implementer's `2287b75` only change files below `squad/work/`.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | note | `docs/anilist.md`, paragraph on the hourly reading ("Your progress stays until you link the account again.") | The sentence can be read as if linking again removed the progress. Linking the same account keeps it (`RenewingLinkKeepsProgress`); only another account or unlinking removes it. | For example: "Your progress stays, but is not updated until you link the account again." |

No blocking finding.

## Previous findings

_N/A._

## Checks run

In the repository:

- `dotnet tool run reihitsu-format --check`: "0 of 516 file(s) need formatting."
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 349 passed, client 951 passed, none failed or skipped.

Docker is not available, so no integration test ran from the repository itself.

Integration tests from an uncommitted copy of the head outside the repository, against PostgreSQL 16 (the committed fixture uses `postgres:19`). Only `PostgreSqlFixture.cs` was replaced, and the copy was built without analyzers:

- `--filter "Category=Integration"`: 258 passed, 10 failed. The 10 need Docker: `PostgreSqlContainerTests.ContainerExecutesQueries` and 9 cases of `ContainerImageTests`. CI has to run them.
- Own mutations of the production code, each with the AniList and progress tests (236). Every one was detected:

| Mutation | Failing tests |
|---|---|
| Throttle never refuses | `SecondAttemptWaitsForRemainingTime`, `SimultaneousAttemptsStartOnce`, `SecondManualSyncIsThrottled`, `UndecryptableTokenExpiresLink` |
| Unchanged progress is written | `UnchangedProgressIsNotWritten` |
| Account is not checked again before storing | `AccountUnlinkedDuringSyncStoresNothing` (both cases) |
| Renewing the link deletes the progress | `RenewingLinkKeepsProgress` |
| No time limit of the manual sync | `ManualSyncIsLimitedInTime` |
| Progress without entry or series is not deleted | `RemovedEntryIsDeleted`, `ProgressOfDeletedSeriesIsDeleted`, `UsersHaveOwnProgress` |

The mutations listed in `04-implementer.md` were not repeated.

Read and compared:

- Criteria, scope items and both answers of the maintainer: each is implemented and has a test. The six notes of the plan review are addressed. The deviations in `04-implementer.md` are complete and justified.
- Endpoint: below the API group with `RequireAuthorization`, acts only on the signed-in user; the token is neither logged nor returned (asserted in `ReadingProgressApiTests`).
- Migration with trigger, model snapshot, soft delete, lock before the first read, repetition after a deadlock including the avatar, resources in `en` and `de`, concept and documentation.
- Layout of the unlink confirmation: looked at the overview screenshots of the implementer (phone and desktop, German and English; valid link, expired link, long name) and read the scripts. The text wraps inside the card and matches the resources. The check was not run again.

Not checked: the query against AniList with a genuine token, and how AniList answers a genuine token that was revoked or has expired.

## Follow-up candidates

_None beyond the two already listed in `00-lead.md`._
