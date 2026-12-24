Role: reviewer
Commit: 6e3b3fd28b6c27910fe5a3e4ad8a70ed25bf893b
Verdict: pass

## Scope
Head `6e3b3fd28b6c27910fe5a3e4ad8a70ed25bf893b`, base `origin/main` `d8c791013c1d6bebbb5b9244cb072177b47a95cf`; full review. The checkout is the named head and the diff is what `06-implementer.md` describes. The merge commit after `27385aa` brings in only the five files of #90.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 9 | note | `src/Tsundoku.Server/Features/Orders/OrderCommandHandler.cs`, `AddItemAsync`, `volume?.Status = VolumeStatus.Ordered` | No wrong behavior today: `CheckVolume` has already rejected a missing volume. The `?.` only satisfies the compiler, but it reads as if the volume could be missing here, and it would then add the item without changing the status instead of failing. | Make the guarantee visible, for example with an explicit `volume == null` check in `AddItemAsync` before `CheckVolume`. |

Numbers continue after the eight findings of the plan reviews.

## Previous findings
_N/A._ The notes 6, 7 and 8 of `05-plan-reviewer.md` were routed to the implementer and are done: the lists in `SyncCommandApiTests` and `ExistingId*` with a tombstoned item, the sentence on the repeated receipt in concept 7.1, and the moving clock in `OrderProjectionTests`.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 380 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 607 passed, server 235 passed, none failed.
- Docker is not available, so the integration tests did not run in their regular form; CI runs them with `postgres:19`. As a substitute, the whole server test project ran in a temporary copy of the head outside the repository, with `PostgreSqlFixture` pointing to a local PostgreSQL 16.16 and analyzers off: 422 passed, 10 failed. The 10 are `ContainerImageTests` (9) and `PostgreSqlContainerTests` (1), which start containers themselves and failed because there is no Docker endpoint.
- Effectiveness of the tests: 14 single faults were put into the same copy, one at a time, and the sync and order tests were run. Every fault was detected.
  - Server (8): order of the open items, item to reopen, repeated receipt, reopening on another status, repeated cancellation, order items of a deleted series, cursor without order items, item ID of a tombstone.
  - Client (6): order of the open items, item to reopen, repeated receipt, ordering a received volume, cancelling an item that is not open, order items of a deleted volume.
- Acceptance criteria of #24 (no comments): every rule of concept 7.1 has a test on both sides, except the derived pre-order status. #27 is open, depends on #24 and has that logic and its unit tests in scope; the approved plan leaves it there. `VolumeIsReceivedWithoutOrder` proves the receipt without an order on both sides.
- Read, not executed: a volume that appears twice in one `CreateOrder` raises its version once on both sides, because `Change` ignores a change without an effect and the server saves once.
- Read: the new commands use the existing authorized endpoint and are validated before their handler; the client code compares neither of the two new errors, as the plan says.
- The three deviations in the implementer's handover are justified. No other one was found.
- The prompt carried no intended solution or hoped-for verdict.

## Follow-up candidates
_None_ beyond those in `04-planner.md`.
