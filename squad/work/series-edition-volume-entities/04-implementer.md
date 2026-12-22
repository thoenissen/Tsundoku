Role: implementer
Commit: f9143cf7a342ee091e665dc6f0b23abdb313f702
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Series/{SeriesType,PublicationStatus,EditionLanguage}.cs`, `Features/Volumes/VolumeStatus.cs` | New enums | Tables and indexes |
| `src/Tsundoku.Data/Entities/{Series,Edition,Volume,CoverImage}.cs` | New synchronized entities | Tables and indexes |
| `src/Tsundoku.Data/Configurations/{Series,Edition,Volume,CoverImage}Configuration.cs` | Lengths, enums as text, relationships, filtered unique indexes | Tables and indexes; duplicates are rejected |
| `src/Tsundoku.Data/TsundokuDbContext.cs` | Four `DbSet`s | Tables and indexes |
| `src/Tsundoku.Data/Migrations/20261222180647_AddCollectionEntities.cs` (with designer and snapshot) | Tables, indexes, change-sequence triggers | Tables and indexes |
| `docs/concept.md`, 6.2 | Optional fields, enum values, ISBN form, cover source, uniqueness and tombstones, enum storage | English documentation |
| `tests/Tsundoku.Server.Tests` | See Tests | Tests added |

Notes of the plan review:
1. `MigrationsCreateEveryTableAndIndex` also asserts the four tables with their index names as literals.
2. The concept states that enum member names are stored (`De` / `En`).
3. `EnumsOfSynchronizedEntitiesAreStoredAsText` asserts that enum properties were found.
4. The concept states that the ISBNs of a deleted series stay taken until its volumes are tombstoned, and that the delete command has to do that.

## Deviations from the plan
- The concept row of `Edition` now lists `Language` as `De` / `En` instead of `de` / `en`, so that the row and the new paragraph agree (follows note 2).

## Tests
- Unit, `TsundokuDbContextTests`: `IsbnIndexIsUniqueAndFiltered`, `AniListMediaIdIndexIsUniqueAndFiltered`, `EnumsOfSynchronizedEntitiesAreStoredAsText`.
- Integration, `CollectionEntitiesTests` (new): `CollectionIsStoredAndLoaded`, `DuplicateIsbnIsRejected`, `VolumesWithoutIsbnDoNotConflict`, `IsbnOfDeletedVolumeCanBeReused`, `DuplicateAniListMediaIdIsRejected`, `AniListMediaIdOfDeletedSeriesCanBeReused`.
- Integration, `DatabaseMigrationTests`: `MigrationsCreateEveryTableAndIndex`.

The tests were written together with the entities and not run before them; without the entities they do not compile.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 175 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"`: client 83 passed, server 94 passed, 0 failed.
- Docker is not available, so the integration tests did not run in the repository as committed. The tests under `Data` and `DatabaseMigrationTests` ran in a throwaway copy whose `PostgreSqlFixture` pointed at a local PostgreSQL 16 (CI uses 18), with analyzers off in that copy: 35 of 36 passed, including every new test and `EverySynchronizedTableHasChangeSequenceTrigger`. The one failure, `ContainerImageTests.DataProtectionKeysSurviveContainerRestart`, was matched by the filter by accident and needs Docker. The remaining integration tests ran nowhere; CI has to run them. Afterwards only one documentation comment in `Volume.cs` changed.
- Migration scripts on the same server: up, down to `AddSystemSettingKeyCaseInsensitiveIndex` and up again succeeded; the four tables were gone after the down script. Server and copy are deleted.

## Repairs
_N/A._

## Follow-up candidates
- The concept states EUR as the currency of `OrderItem.Price`, but none for `Volume.ListPrice`. To be settled before a page shows or enters list prices.
