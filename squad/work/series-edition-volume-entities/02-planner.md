Role: planner
Commit: 39ca65dc7816f46053a3d2c31046329bff7d1fe2
Verdict: plan ready

## Goal
Issue #15 adds the tables that hold the shared collection: series linked to AniList, their editions, the volumes of an edition with an individual status, and cover images. Nothing changes in the UI yet; #17 (covers), #18 (change feed and commands) and #19 (add series) build on it. From now on the database itself guarantees that an ISBN belongs to one volume and an AniList medium to one series. Deleted volumes and series do not count, so a deleted series can be added again as a fresh one.

## Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| Migration creates all tables and indexes | Migration `AddCollectionEntities` with `series`, `editions`, `volumes`, `cover_images`, their indexes and change-sequence triggers | `DatabaseMigrationTests.MigrationsCreateEveryTableAndIndex` (integration, new); `VersioningInterceptorTests.EverySynchronizedTableHasChangeSequenceTrigger` (integration, existing, covers the new tables automatically); `TsundokuDbContextTests.MigrationsMatchModel` (unit, existing) |
| Duplicate ISBNs are rejected | Filtered unique index `ix_volumes_isbn` | `CollectionEntitiesTests.DuplicateIsbnIsRejected` (integration); `TsundokuDbContextTests.IsbnIndexIsUniqueAndFiltered` (unit) |
| Duplicate AniList media IDs are rejected | Filtered unique index `ix_series_ani_list_media_id` | `CollectionEntitiesTests.DuplicateAniListMediaIdIsRejected` (integration); `TsundokuDbContextTests.AniListMediaIdIndexIsUniqueAndFiltered` (unit) |
| English only | All new code, comments and concept changes | Review |
| Formatted, no warnings, tests added and passing | `reihitsu-format`, Release build, tests below | `reihitsu-format --check`, build, test run; integration tests in CI |

## Approach
Follows the existing pattern of `AppUser`: entity in `src/Tsundoku.Data/Entities`, `IEntityTypeConfiguration` in `src/Tsundoku.Data/Configurations` (found by `ApplyConfigurationsFromAssembly`), `DbSet` on `TsundokuDbContext`. `OnModelCreating` already applies versioning, the soft-delete filter, the change-sequence index and `ClientNoAction` to every `EntityBase` type, so it needs no change.

**`src/Tsundoku.Shared`** (enums are shared because concept 3.2 places them there and `Tsundoku.Data` already references the project)
- `Features/Series/SeriesType.cs`: `Manga`, `LightNovel`
- `Features/Series/PublicationStatus.cs`: `Releasing`, `Finished`, `NotYetReleased`, `Cancelled`, `Hiatus`
- `Features/Series/EditionLanguage.cs`: `De`, `En`
- `Features/Volumes/VolumeStatus.cs`: `NotOwned`, `Wishlist`, `Ordered`, `Received`

**`src/Tsundoku.Data/Entities`** (all derive from `EntityBase`; "required" means the C# `required` modifier and a non-null column)

| Entity | Property | Type | Column constraint |
|---|---|---|---|
| `Series` | `AniListMediaId` | required `int` | filtered unique index |
| | `Type` | required `SeriesType` | text, max 20 |
| | `TitleRomaji` | required `string` | max 500 |
| | `TitleEnglish`, `TitleNative` | `string?` | max 500 |
| | `CoverImageId` | `Guid?` | FK to `cover_images` |
| | `AniListVolumeCount` | `int?` | |
| | `PublicationStatus` | `PublicationStatus?` | text, max 20 |
| `Edition` | `SeriesId` | required `Guid` | FK to `series` |
| | `Name` | required `string` | max 200 |
| | `Language` | required `EditionLanguage` | text, max 20 |
| | `Publisher` | `string?` | max 200 |
| | `IsSpecialEdition` | `bool` | |
| `Volume` | `EditionId` | required `Guid` | FK to `editions` |
| | `Number` | required `decimal` | `numeric`, no precision |
| | `Label` | `string?` | max 200 |
| | `Isbn` | `string?` | max 13, filtered unique index |
| | `ReleaseDate` | `DateOnly?` | |
| | `ListPrice` | `decimal?` | `numeric(10,2)` |
| | `CoverImageId` | `Guid?` | FK to `cover_images` |
| | `Status` | `VolumeStatus` | text, max 20 |
| | `ReceivedAt` | `DateTimeOffset?` | |
| `CoverImage` | `ContentType` | required `string` | max 100 |
| | `Data` | required `byte[]` | `bytea` |
| | `Source` | `string?` | max 2048 |

**`src/Tsundoku.Data/Configurations`**: `SeriesConfiguration`, `EditionConfiguration`, `VolumeConfiguration`, `CoverImageConfiguration`.
**`src/Tsundoku.Data/TsundokuDbContext.cs`**: `DbSet`s `Series`, `Editions`, `Volumes`, `CoverImages`, which yield the table names above.

Decisions:
- **`CoverImage` derives from `EntityBase`.** Concept 9 keeps cover images in the client's offline copy, and 6.2 names only `SystemSetting` as never synchronized.
- **No navigation properties.** Relationships are configured with `HasOne<T>().WithMany().HasForeignKey(...)`, as in `RelationshipTestDbContext`. The concept lists only the ID fields, and nothing needs navigations yet. EF creates the foreign-key indexes by convention.
- **Enums are stored as text** with `HasConversion<string>()`. Reordering or inserting a member cannot change the meaning of stored rows, and the data stays readable in SQL and backups.
- **`EditionLanguage` members are `De` and `En`**, the values from the issue in C# casing. The stored text is therefore `De` / `En`.
- **Deleted series do not block their AniList media ID** (maintainer answer). The unique index ignores tombstones, like the ISBN index, so no restore logic is needed.
- **`Number` has no fixed precision.** PostgreSQL silently rounds to a declared scale, and `numeric(6,2)` would return `1` as `1.00`. Plain `numeric` returns what was stored.
- **`Label` is optional**; without one the number is displayed.
- **`TitleRomaji` is the one mandatory title**, so every series has something to display. The other two are optional.
- **`Isbn` holds ISBN-13 digits without separators.** The index compares text, so two spellings of one ISBN would not collide. The entity documentation states the form, and the length of 13 rejects hyphenated ISBN-13 values. Validation and normalization of input belong to #22.
- **`CoverImage.Source`** is the URL the image was downloaded from, or `null` for an uploaded image (the two origins in #17).
- **Default status:** `NotOwned` is the first member (value 0), so a new `Volume` starts there, matching concept 7.1.

## Data and migrations
Create after the model is complete:

```shell
dotnet tool run dotnet-ef migrations add AddCollectionEntities --project src/Tsundoku.Data --startup-project src/Tsundoku.Data
```

Then by hand, as in `20261216171258_AddChangeSequenceTrigger.cs`:
- `Up`: after the `CreateTable` calls, `migrationBuilder.CreateChangeSequenceTrigger(...)` for `cover_images`, `series`, `editions`, `volumes`.
- `Down`: `DropChangeSequenceTrigger(...)` for the same four tables **before** the `DropTable` calls; `DROP TRIGGER` fails once its table is gone.

Run `reihitsu-format` over `src/Tsundoku.Data/Migrations`. The existing migrations have classes named after their files (`_<timestamp>_<Name>`); the new one must end up the same.

Expected indexes:
- `ix_volumes_isbn`: unique, filter `isbn IS NOT NULL AND NOT is_deleted`
- `ix_series_ani_list_media_id`: unique, filter `NOT is_deleted`
- `ix_editions_series_id`, `ix_volumes_edition_id`, `ix_volumes_cover_image_id`, `ix_series_cover_image_id`
- `ix_<table>_change_sequence` on all four tables

The generated foreign keys must not contain a cascading `onDelete`.

Local check of the migration: Docker is unavailable here, but PostgreSQL 16 server binaries are in `/usr/lib/postgresql/16/bin`. Start a temporary cluster outside the repository (`initdb` refuses to run as root), apply the output of `dotnet-ef migrations script`, then the script from `AddCollectionEntities` back to `AddSystemSettingKeyCaseInsensitiveIndex`. This exercises `Up` and `Down`; the tests themselves use `postgres:18` in CI.

## Localization and configuration
_None._ No UI text and no settings. Display names for the enum values come with the pages that show them.

## Concept and documentation
`docs/concept.md`, section 6.2 only:
- `Series`: mark `TitleEnglish`, `TitleNative`, `CoverImageId`, `AniListVolumeCount` and `PublicationStatus` as optional; mark `AniListMediaId` as unique; list the values of `PublicationStatus`.
- `Edition`: mark `Publisher` as optional.
- `Volume`: mark `Label`, `ReleaseDate`, `ListPrice`, `CoverImageId` and `ReceivedAt` as optional; list the values of `Status`; describe `Isbn` as ISBN-13 digits without separators.
- `CoverImage`: `Source` is the download URL, empty for uploads.
- Below the table, one short paragraph: uniqueness of `Isbn` and `AniListMediaId` ignores tombstones, so a deleted series can be added again as a new one, and enum values are stored as text.

`docs/architecture.md` needs no change.

## Tests
All in `tests/Tsundoku.Server.Tests`.

`Data/TsundokuDbContextTests.cs` (unit, runs without Docker). Read index filters from the design-time model (`context.GetService<IDesignTimeModel>().Model`), because the runtime model may not carry them.
- `IsbnIndexIsUniqueAndFiltered`: the index on `Volume.Isbn` is unique and has the filter above.
- `AniListMediaIdIndexIsUniqueAndFiltered`: the index on `Series.AniListMediaId` is unique and has the filter `NOT is_deleted`.
- `EnumsOfSynchronizedEntitiesAreStoredAsText`: every enum property of an `EntityBase` type maps to a string column.

`Data/CollectionEntitiesTests.cs` (new, `Category=Integration`), with the setup of `VersioningInterceptorTests` (`PostgreSqlFixture`, new database, `MigrateAsync`, `VersioningInterceptor`):
- `CollectionIsStoredAndLoaded`: a series, edition, volume and cover image with every field set are equal after loading in a new context, including `Number = 2.5`, the enums, `DateOnly` and the image bytes.
- `DuplicateIsbnIsRejected`: the same ISBN on volumes of two different editions throws `DbUpdateException` whose inner `PostgresException` has `UniqueViolation` and constraint `ix_volumes_isbn`.
- `VolumesWithoutIsbnDoNotConflict`: two volumes without an ISBN are saved.
- `IsbnOfDeletedVolumeCanBeReused`: after a soft delete, another volume can take the ISBN.
- `DuplicateAniListMediaIdIsRejected`: same assertion with constraint `ix_series_ani_list_media_id`.
- `AniListMediaIdOfDeletedSeriesCanBeReused`: a new series can take the ID of a soft-deleted one.

`Infrastructure/Database/DatabaseMigrationTests.cs` (integration):
- `MigrationsCreateEveryTableAndIndex`: after startup, `pg_indexes` contains every table and index name of the model.

## Out of scope
- Orders and reading progress, as the issue states.
- DTOs, commands and the change feed (#18), cover download and serving (#17), AniList mapping (#16), ISBN checksum validation (#22).
- Soft-deleting the children of a deleted series or edition: domain logic of the delete commands (#18, #23).

## Open questions
_None._

## Notes
- The dependency #7 is closed, and the issue has no comments. No criterion holds already or contradicts the concept.
- The issue lists no enum for `PublicationStatus`, and the concept gives the field no values. The plan uses the five media statuses of AniList, from general knowledge of its API; #16 maps them.
- AniList can declare titles as absent. If `romaji` is missing, the mapping in #16 / #19 has to fall back to another title.
- An empty string counts as an ISBN for the index. The commands in #18 have to store `null` instead.
- `Tsundoku.Server.Features.Series` as a namespace (needed from #18 or #19 on) hides the entity type `Series` in every `Tsundoku.Server.Features.*` namespace. Those files will need an alias or a qualified name. `Tsundoku.Data` and the planned tests are not affected.
- `CoverImage` as a synchronized entity carries its bytes; #18 has to decide how the change feed represents it.
- The issue does not ask for a unique volume number per edition, so duplicates remain possible.

## Revision
Replaces `01-planner.md`.
- **Maintainer answer to open question 1 (option A, deleted series do not count):** the index `ix_series_ani_list_media_id` has the filter `NOT is_deleted`. The answer is worked into the goal, the acceptance criteria, the decisions, the expected indexes, the concept changes and the tests. The unit test is now named `AniListMediaIdIndexIsUniqueAndFiltered`.
- Nothing else in the plan changed.

## Follow-up candidates
_None._
