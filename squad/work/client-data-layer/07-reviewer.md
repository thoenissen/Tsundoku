Role: reviewer
Commit: d220c4753f9579d8673aa37502837c49b09e01c3
Verdict: pass

## Scope

Full review of `d220c47` against `origin/main` (`5096442`, also the merge base). The commits after `8edb307`, the commit named in `06-implementer.md`, only change files under `squad/work/`. The diff matches that handover.

## Findings

No blocking finding. The numbers continue those of the plan reviews.

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 11 | note | `src/Tsundoku.Server/Features/Sync/SyncEndpoints.cs`, `ExecuteCommandsAsync` | `Content-Type: application/json; charset=foo` gives 500 instead of 400 or 415: `ReadFromJsonAsync` throws `InvalidOperationException` for an unknown charset. No command is executed, and the own client never sends such a header. Confirmed by a request | Answer it like the other malformed requests |
| 12 | note | `src/Tsundoku.Server/Features/Sync/SyncCommandExecutor.cs`, `ChangeTracker.Clear()` | The code is right, but no test covers it: with the line removed, all 27 tests of `Features/Sync` pass. By reading, without it a command would reuse the entity tracked by an earlier command of the same request and miss a change another request committed in between | A test in which another writer changes an entity between two commands of one request |
| 13 | note | `src/Tsundoku.Shared/Features/Sync/SyncCommandValidator.cs`, `AreSeriesValuesValid` | `AniListMediaId` is not checked, so 0 or a negative ID is stored as a series without a valid medium. The plan does not list this rule. Found by reading | Require a positive ID |

## Previous findings

_N/A._ This is the first review of the implementation. The notes 8, 9 and 10 of `05-plan-reviewer.md` are implemented as `00-lead.md` decided.

## Criteria

| Criterion of #18 | Result | Proof |
|---|---|---|
| Pages use only the store and the dispatcher | holds | The server has no entity endpoints. `ComponentsDoNotInjectServerAccess` also finds private `@inject` properties and allows `SyncService` only in `MainLayout` |
| The same command twice is applied once | holds | `RepeatedCommandIsAppliedOnce`, `SimultaneousRepeatedCommandIsAppliedOnce`; the second fails without the lock |
| A second client sees changes after a pull | holds | `SecondClientSeesChangesAfterPull`, `FeedReadsOneSnapshot`; the second fails with `ReadCommitted` |
| English only | holds | Read the code, comments and documents of the diff |
| Formatter, build, tests | holds | See `Checks run` |
| UI texts in `en` and `de` | holds | The change adds no UI text |

The deviations in `06-implementer.md` are justified, and I found no unlisted one. The concept and `docs/architecture.md` agree with the code, including the rule that a deletion stands.

## Checks run

In the repository, on the reviewed commit:

- `dotnet tool run reihitsu-format --check`: `0 of 265 file(s) need formatting`, exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 154 passed, server 135 passed, none failed or skipped.

Docker is not available, so the integration tests ran in a temporary copy outside the repository, with `PostgreSqlFixture` pointed at a local PostgreSQL 16 instead of `postgres:19`:

- `Category=Integration`: 136 passed, 10 failed. All 10 need Docker themselves (9 `ContainerImageTests`, `PostgreSqlContainerTests.ContainerExecutesQueries`). They have not run on this change; CI has to run them, and all others against PostgreSQL 19.

Additional checks in temporary copies:

- **Removed or changed one line at a time and ran the sync or client tests.** Tests fail for: the isolation level of the feed, the advisory lock, the deletion of volumes with their series, the order of requests, the removal of acknowledged commands, and the removal of unanswered commands (with and without a successful pull). They do not fail for `ChangeTracker.Clear()` (finding 12).
- **Projection against the server.** 360 random batches with all command types went through the real client and server. The view before the answer equaled the view after the pull every time, ignoring the exact time in `ReceivedAt`. The batches produced every status except `Duplicate` and every error except `Invalid`.
- **Unusual requests.** An unpaired surrogate and numbers out of range give 400; extreme volume numbers and dates are stored and returned unchanged.
- **Published client.** The trimmed release client was opened in headless Chrome with a stubbed HTTP handler: a pull, four command types and their results were read and written correctly. This closes the gap named in `06-implementer.md` for the serialization. The signed-in app against a real server was not opened in a browser.

The copies, the database and the processes are removed.

## Follow-up candidates

- `src/Tsundoku.Server/Features/Setup/SetupEndpoints.cs`, `CompleteAsync`: reads the body the same way, so an unknown charset should give 500 there too (by reading, not run). Existed before this change.
