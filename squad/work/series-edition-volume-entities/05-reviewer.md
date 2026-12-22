Role: reviewer
Commit: 5297110ad371bd66f3ce4e10a53cf501a027e466
Verdict: pass

## Scope
Head `5297110ad371bd66f3ce4e10a53cf501a027e466`, base `origin/main`; full review. The checkout is the named head. The diff outside `squad/work/` is what `04-implementer.md` lists; the two commits after its `Commit` line touch only `squad/work/`.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings
_N/A._

## Checks run
In the repository, at the reviewed commit:
- `dotnet tool run reihitsu-format --check`: 0 of 175 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"`: client 83 passed, server 94 passed, 0 failed. Docker is not available, so the integration tests did not run in the repository as committed; CI has to run them.

In a throwaway clone (deleted), with `PostgreSqlFixture` pointed at a temporary local PostgreSQL 16 (deleted; CI uses 18) and analyzers off:
- Server tests without `ContainerImageTests`: 201 of 202 passed, including every new test and `EverySynchronizedTableHasChangeSequenceTrigger`. The one failure, `PostgreSqlContainerTests.ContainerExecutesQueries`, starts a container itself and needs Docker. `ContainerImageTests` was excluded for the same reason and ran nowhere.
- Effectiveness of the new tests, each change made alone and reverted:
  - Both indexes in the migration not unique: `DuplicateIsbnIsRejected` and `DuplicateAniListMediaIdIsRejected` fail.
  - Both index filters in the migration without `is_deleted`: `IsbnOfDeletedVolumeCanBeReused` and `AniListMediaIdOfDeletedSeriesCanBeReused` fail.
  - No trigger on `volumes` and a renamed `ix_volumes_edition_id`: `EverySynchronizedTableHasChangeSequenceTrigger` and `MigrationsCreateEveryTableAndIndex` fail, among others.
  - No filters in the model and no text conversion of `Edition.Language`: `IsbnIndexIsUniqueAndFiltered`, `AniListMediaIdIndexIsUniqueAndFiltered`, `EnumsOfSynchronizedEntitiesAreStoredAsText` and `MigrationsMatchModel` fail, among others.
- Migration scripts: up, down to `AddSystemSettingKeyCaseInsensitiveIndex` and up again succeeded; the down script removed exactly the four new tables. The created index definitions carry the planned filters.

By reading:
- #15 (no comments): both functional criteria hold and are proved by the tests above; code, comments and documentation are in English.
- The change matches `02-planner.md`, takes in the four notes of `03-plan-reviewer.md`, and the one listed deviation (`De` / `En` in the concept row) follows note 2.
- No foreign key cascades, no owned types, no new configuration, no UI text, no `TODO` or issue number in the changed source. The concept agrees with the code, and the filter on deleted series follows the maintainer's answer in `00-lead.md`.
- The concept does say "currency (always EUR)" in the Localization paragraph, as `00-lead.md` states when it drops the candidate on `Volume.ListPrice`.

## Follow-up candidates
_None._
