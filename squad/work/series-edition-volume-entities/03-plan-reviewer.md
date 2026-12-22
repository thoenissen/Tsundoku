Role: plan-reviewer
Commit: 58ced75e9fda29065c64c6e6e6f6b2f564568d68
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Tests, `MigrationsCreateEveryTableAndIndex` | The expected names come from the model, so the test proves "the migration covers the model", not "all tables and indexes of this issue exist". It would pass without the change, and also if a relationship and its index were missing from the model. No other test checks the foreign-key indexes. | The plan compares `pg_indexes` with "every table and index name of the model"; its expected indexes are listed only as prose under `Data and migrations`. | Additionally assert the four table names and the index names listed in the plan as literals. |
| 2 | note | Approach, `EditionLanguage`; Concept and documentation | The concept keeps `Language` (`de` / `en`) and gains the sentence that enum values are stored as text. Together they suggest the stored text is `de` / `en`, while the plan stores `De` / `En`. | Concept 6.2, row `Edition`; plan decision "`EditionLanguage` members are `De` and `En`". | State the stored form in the new concept paragraph (enum member names, so `De` / `En`). |
| 3 | note | Tests, `EnumsOfSynchronizedEntitiesAreStoredAsText` | A check over a filtered list passes when the list is empty. | The neighboring tests in `TsundokuDbContextTests` guard this with `Assert.NotEmpty`. | Assert that enum properties were found. |
| 4 | note | Goal; Out of scope | "A deleted series can be added again as a fresh one" holds for the series row only. While the volumes of the deleted series are not tombstoned, their ISBNs stay taken and the new series cannot use them. | The filter of `ix_volumes_isbn` looks at the volume's own `is_deleted`; deletes never cascade (concept 6.1). | Mention it in the new concept paragraph, so that the delete commands of #18 and #23 tombstone the children. |

## Previous findings
_N/A._

## Maintainer questions
_None._

## Checked
- **Coverage:** read #15 (no comments). Every criterion has a planned change and a named test or check; the scope items (four entities, enums, decimal `Number`, `Label`, both unique indexes, migration, integration tests) are all in the plan, and the exclusions are reasoned.
- **Premise, by reading:** #7 is closed. `TsundokuDbContext`, the `AppUser` configuration, `CreateChangeSequenceTrigger` / `DropChangeSequenceTrigger`, `RelationshipTestDbContext`, `VersioningInterceptorTests` and `DatabaseMigrationTests` are as the plan describes. `Tsundoku.Data` references `Tsundoku.Shared`.
- **Premise, by prototype:** built the entities, configurations and migration in a throwaway copy outside the repository (deleted afterwards; some maximum lengths left out). The generated table and index names, filters and class name match the plan, and no foreign key cascades.
- **Database behavior, by prototype on a local PostgreSQL 16 (CI uses 18):** a duplicate ISBN and a duplicate AniList media ID fail with constraints `ix_volumes_isbn` and `ix_series_ani_list_media_id`; both values can be reused after a soft delete; several volumes without an ISBN are accepted; `2.5` is returned unchanged; the migration runs down and up again. The existing tests under `Data` and `DatabaseMigrationTests` passed with the new model, including the trigger test for every synchronized table.
- **Index filter in unit tests:** reading it from the design-time model works.
- **Concept:** compared with 3.2, 6.1, 6.2, 7.1, 8.3 and 9. The concept changes are clarifications; the one domain rule, uniqueness of deleted series, follows the maintainer's answer in `00-lead.md`.
- **Conventions:** `EntityBase`, no owned types, no cascades, migration with triggers, no configuration, no UI text.
- **Simplicity:** follows the `AppUser` pattern and adds no dependency, setting or abstraction.
- **Open questions:** the plan has none. The `PublicationStatus` values and the optional fields are technical choices that the plan states openly.
- **Not checked:** the full test suite, and `reihitsu-format --check` on the prototype. The AniList status values were not checked against its API.

## Follow-up candidates
_None._
