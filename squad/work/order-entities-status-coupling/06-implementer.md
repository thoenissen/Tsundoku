Role: implementer
Commit: ac1ac43d8c344137667149aed744e55d29513856
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Orders/*`, `Features/Volumes/MarkVolumeReceivedCommand.cs` | DTOs, six commands, `OrderLimits`, `OrderItemRules` | Rules of 7.1; receipt without an order |
| `src/Tsundoku.Shared/Features/Sync/*`, `Features/Volumes/VolumeLimits.cs` | Command registration, feed lists, errors `VolumeReceived` and `OrderItemDelivered`, validation; price limits also cover order items | Rules of 7.1 |
| `src/Tsundoku.Data/` (entities, configurations, context, migration `AddOrders`) | Tables `orders` and `order_items` with change sequence triggers | Entities of 6.2 |
| `src/Tsundoku.Server/Features/Orders/*` | `OrderCommandHandler`, `OrderItemUpdater` | Rules of 7.1 |
| `src/Tsundoku.Server/Features/Volumes/VolumeCommandHandler.cs`, `Features/Series/*CommandHandler.cs` | Receipt delivers, undo reopens; deletions remove the order items | Rules of 7.1 |
| `src/Tsundoku.Server/Features/Sync/*` | Executor, registration, mapping, change feed including its cursor | Change feed |
| `src/Tsundoku.Client/Features/Sync/*` | State, store queries, projection of all six commands and the coupling | Rules of 7.1 |
| `docs/concept.md` (6.1, 6.2, 7.1, 9), `docs/architecture.md` | As planned | Documentation |

Notes of `05-plan-reviewer.md`:
- 6: `SyncCommandApiTests.ChangeOfUnknownEntityIsRejected` covers `UpdateOrder`, `UpdateOrderItem`, `CancelOrderItem` and `MarkVolumeReceived`; `ChangeOfDeletedEntityIsRejectedAndLogged` covers `MarkVolumeReceived`. `ExistingId*` uses the ID of an existing item and of an item deleted with its volume, on both sides. `CreateWithExistingIdIsRejected` was not extended, because `ExistingIdIsRejected` has these cases for both creating commands.
- 7: concept 7.1 states that marking a received volume as received again does not deliver a further item.
- 8: the clock of `OrderProjectionTests` moves on by an hour after every receipt.

## Deviations from the plan
- `tests/Tsundoku.Server.Tests/Features/Sync/CollectionSnapshot.cs` is an additional helper: it copies what a store shows, for `ProjectionMatchesServerForOrders`.
- The log message of `SyncCommandExecutor` for refused commands, and the comments of `NotFound`, `Deleted` and `SyncCommandOutcome.CurrentVersion`, also name a volume to order.
- `UndoingReceiptReopensItem` runs with both orders of the two item IDs.

## Tests
- New: `OrderProjectionTests`, `OrderItemRulesTests` (client); `OrderCommandApiTests`, `ClientSynchronizationTests.ProjectionMatchesServerForOrders`, `ChangeFeedApiTests.OrderChangesMoveCursor` (server, integration).
- Changed as the plan lists: `CommandProjectionTests`, `SyncCommandValidatorTests`, `SyncCommandSerializationTests`, `CollectionStoreTests`, `SyncTestData`, `CollectionServerStub`, `SyncCommandApiTests`, `ChangeFeedApiTests`, `ChangeFeedServiceTests`, `SyncCommandExecutorTests`, `SyncCommandFactory`, `CollectionEntitiesTests`, `DatabaseMigrationTests`.
- Before the projection was implemented, all 25 cases of `OrderProjectionTests` and two cases of `CommandProjectionTests` failed. The server tests were written after the server code and were not seen failing.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 380 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"`: client 603 passed, server 235 passed, none failed.
- Docker is not available, so the integration tests did not run in their regular form. As a substitute, a temporary copy of the tree outside the repository ran the complete server test project with `PostgreSqlFixture` pointing to a local PostgreSQL 16 (CI uses `postgres:19`): 422 passed, 10 failed. The 10 are `ContainerImageTests` (9) and `PostgreSqlContainerTests` (1), which start containers themselves and failed with `DockerUnavailableException`. Analyzers were off in this copy.
- The SQL scripts of all migrations, of reverting `AddOrders` and of applying it again ran without an error on the same database; no table or trigger was left after reverting.

## Repairs
_N/A._

## Follow-up candidates
_None_ beyond those in `04-planner.md`.
