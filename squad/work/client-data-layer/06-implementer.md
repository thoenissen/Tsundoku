Role: implementer
Commit: 8edb3075869ef1cea147acadf3b89c15a4018f98
Verdict: done

## Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Sync`, `Features/Series`, `Features/Volumes` | Commands, DTOs, results, limits, `SyncCommandValidator`, `VolumeReceipt`; `EditionLanguage` and `VolumeStatus` travel as names | Contracts for all criteria |
| `src/Tsundoku.Data` | `CommandLog` with configuration, `DbSet` and migration `AddCommandLog`; `AcquireChangeSequenceLockAsync`; configurations use the shared limits | Applied once |
| `src/Tsundoku.Server/Features/Sync` | `GET /api/sync/changes`, `POST /api/sync/commands`, `ChangeFeedService`, `SyncCommandExecutor` | Applied once; second client |
| `src/Tsundoku.Server/Features/Series`, `Features/Volumes` | Handlers for series, editions and volumes | Applied once; second client |
| `src/Tsundoku.Server/Program.cs`, `Infrastructure/Api/ApiExtensions.cs` | Registration and mapping | Second client |
| `src/Tsundoku.Client/Features/Sync` | `SyncClient`, `CollectionStore`, `CommandProjection`, `SyncService`, `CommandDispatcher` | Store and dispatcher only; second client |
| `src/Tsundoku.Client/Layout/MainLayout.razor.cs`, `Program.cs` | First pull after the sign-in; registration | Second client |
| `docs/concept.md` 6.1, 7.1, 9; `docs/architecture.md` | The changes the plan lists, and the `ReceivedAt` rule in 7.1 | English documentation |

Notes of the second plan review, as decided in `00-lead.md`:

- 8: `SyncService` is forbidden in components; `MainLayout` is the only exception.
- 9: every `Rejected` / `Deleted` result is logged, also for a create below a deleted parent (`CreateBelowDeletedParentIsRejectedAndLogged`). There, the logged current version is that of the parent.
- 10: concept 7.1 states when `ReceivedAt` is kept and cleared.

## Deviations from the plan

Small and internal only:

- Abstract records `SyncEntityDto`, `SeriesDataCommand`, `EditionDataCommand` and `VolumeDataCommand` hold the fields that several DTOs or commands share. The JSON is not affected.
- Further helper types: `SyncCommandOutcome`, `SyncDtoMapper` and `SyncQueryableExtensions` on the server, `PendingCommand` and `CollectionState` on the client.
- The projection also skips commands with an AniList ID or ISBN that another entity in the store already uses. The plan asks for the same rules as the handlers; without this, a following command would carry a wrong `BaseVersion`.
- A response whose results do not match the sent commands counts as "no result".
- `ComponentsDoNotInjectServerAccess` compares type names, because the client does not reference the package of `IHttpClientFactory`.

## Tests

All tests named in the plan exist under the planned names. In addition:

- Server: `CreateBelowDeletedParentIsRejectedAndLogged`, `InvalidCommandIsRejected`, `DuplicateIsbnOfUpdateIsRejected`.
- Client: `UnusableAnswerRollsBack`, `TimeoutRollsBack`, `EmptyDispatchSendsNothing`, `CollectionIsNotLoadedWithoutUser`.

## Checks run

In the repository, on the committed state:

- `dotnet tool run reihitsu-format --force -- <changed paths>`: `Formatted 0 of 79 file(s)`; `--check`: `0 of 265 file(s) need formatting`, exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 154 passed, server 135 passed, none failed or skipped.

Docker is not available, so no integration test ran in the repository itself. They ran in a temporary copy of the working tree outside the repository, in which only `PostgreSqlFixture` was changed to use a local PostgreSQL 16 instead of the `postgres:19` container. The copy and the instance are removed, nothing of it is committed:

- All tests with `Category=Integration`: 136 passed, 10 failed. The 10 need Docker themselves (9 `ContainerImageTests`, `PostgreSqlContainerTests.ContainerExecutesQueries`) and failed with `DockerUnavailableException`. They have not run on this change; CI has to run them.
- The 27 tests of `Features/Sync`: passed in three further consecutive runs.
- With `ReadCommitted` instead of `RepeatableRead`, `FeedReadsOneSnapshot` fails.
- Without the advisory lock at the start, `SimultaneousRepeatedCommandIsAppliedOnce` fails (4 of 4 runs).

The app was not opened in a browser, and no published (trimmed) client was built.

## Repairs

_N/A._

## Follow-up candidates

None beyond the two already recorded in `00-lead.md`.
