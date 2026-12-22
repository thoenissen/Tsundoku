Role: implementer
Commit: 8cc5979978bf44522c76ca65d4150424d0dc59df
Verdict: done

Repair round 1: notes 11, 12 and 13 of `07-reviewer.md`.

## Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/Sync/SyncEndpoints.cs` | An unknown charset is answered with 415 | Note 11 |
| `src/Tsundoku.Shared/Features/Sync/SyncCommandValidator.cs` | `CreateSeriesCommand` needs a positive `AniListMediaId`; otherwise `Invalid` | Note 13 |
| `tests/Tsundoku.Server.Tests/Features/Sync/SyncCommandExecutorTests.cs`, `AfterFirstCommitInterceptor.cs` (new) | Test with another writer between two commands of one request | Note 12 |
| `tests/Tsundoku.Server.Tests/Features/Sync/SyncCommandApiTests.cs`, `tests/Tsundoku.Client.Tests/Features/Sync/SyncCommandValidatorTests.cs` | Tests for the two fixes | Notes 11, 13 |

## Deviations from the plan

The plan does not list the rule for `AniListMediaId`; `00-lead.md` routed it as note 13. Otherwise _None._

## Tests

| Test | Without the fix |
|---|---|
| `MalformedRequestIsRejected` (extended by an unknown charset) | 500 instead of 415 |
| `CommandSeesChangeCommittedAfterPreviousCommand` (new) | With `ChangeTracker.Clear()` removed: `DbUpdateConcurrencyException` |
| `AniListMediaIdIsChecked` (new; 1, 0, -1) | 0 and -1 are accepted |

`CommandSeesChangeCommittedAfterPreviousCommand` creates a series, lets a second context change its title after the first commit, and then runs an update based on version 1. It expects `Conflict`, the title of the last command, and version 3.

## Checks run

In the repository, on the committed state of the code:

- `dotnet tool run reihitsu-format --force -- <changed paths>`: `Formatted 0 of 6 file(s)`; `--check`: `0 of 267 file(s) need formatting`, exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 157 passed, server 135 passed, none failed or skipped.

Docker is not available, so no integration test ran in the repository itself. They ran in a temporary copy outside the repository, with `PostgreSqlFixture` pointed at a local PostgreSQL 16 instead of `postgres:19` and the analyzers switched off for the build:

- `Category=Integration`, with the fixes: 137 passed, 10 failed. The 10 need Docker themselves (9 `ContainerImageTests`, `PostgreSqlContainerTests.ContainerExecutesQueries`) and failed with `DockerUnavailableException`. CI has to run them, and all others against PostgreSQL 19.
- `Features/Sync` before the fixes and with `ChangeTracker.Clear()` removed: 26 passed, 2 failed, the two named in `Tests`.

The copy and the database are removed; nothing of them is committed.

## Repairs

- 11: `fixed`. `ReadFromJsonAsync` reports an unknown charset as `InvalidOperationException`; the endpoint now answers it with 415, like a content type that is not JSON. The catch covers every `InvalidOperationException` of reading the body, not only that of the charset, because the exception carries no more specific type.
- 12: `fixed`. The production code is unchanged; the new test covers the line. Without the line, the request ends with an exception. The missed change that the note expected does not occur in this case, because the version is a concurrency token.
- 13: `fixed`. Only `CreateSeriesCommand` carries the ID, so `UpdateSeriesCommand` needs no rule.

## Follow-up candidates

None beyond those already recorded in `00-lead.md`.
