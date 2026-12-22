Role: implementer
Commit: 3327d496c648452d091fd165a6ace90057fae89b
Verdict: done

The run has one issue, so the sections below are those of #16. This handover covers the merge of `origin/main` (`016ffeb`, #71) into the branch; `06-implementer.md` covers the implementation.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Series/PublicationStatus.cs` | Conflict (added on both sides): main's version, including its order of values and comments, plus the `JsonStringEnumConverter` attribute of this branch | Mapped results |
| `src/Tsundoku.Shared/Features/Series/SeriesType.cs` | Conflict (added on both sides): main's version plus the same attribute | Mapped results |
| `docs/concept.md` 6.2 | Conflict: main's rows for `Series`, `Edition` and `Volume`. Main's `Series` row already lists all values of `PublicationStatus`, so nothing of this branch is lost | Documentation |

- Both sides defined the same members, so the AniList mapping needed no change. The attribute is kept because the search endpoint returns the values as text.
- The database is not affected: `SeriesConfiguration` stores both enums with `HasConversion<string>()`, which does not use the JSON attribute or the order.
- `git diff origin/main -- src/Tsundoku.Data` is empty, so main's entities, configurations and migration are unchanged.
- Section 8.1 of the concept and `docs/operations.md` merged without a conflict and contain the text of this branch.

## Deviations from the plan

The plan adds the two enums; they now come from main, and this branch only adds the attribute.

## Tests

None added or changed by the merge resolution.

## Checks run

On the merged tree:

- `dotnet tool run reihitsu-format --force -- src tests`: 0 files changed. `dotnet tool run reihitsu-format --check`: exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 83 passed, server 132 passed, none failed or skipped.
- **Not run as designed:** the integration tests, because Docker is not available.
- **Substitute for them:** a copy outside the repository with `PostgreSqlFixture` pointed at one local PostgreSQL 16 server with `max_connections=1000`. All server tests except the container tests passed in 2 of 2 runs (241 each), including main's migration and entity tests and `AniListApiTests`. CI uses PostgreSQL 19 since the merge, which was not tried.
- **Not run at all:** the tests matching `FullyQualifiedName~Container` (`ContainerImageTests`, `PostgreSqlContainerTests`), which need Docker.

## Repairs

_N/A._

## Follow-up candidates

_None_ beyond those in `06-implementer.md`.
