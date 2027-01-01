Role: reviewer
Commit: f311b038d447d9ba3664039c9a81f86cb44e5199
Verdict: findings

## Scope

Full review of #33. Head `f311b038d447d9ba3664039c9a81f86cb44e5199`, base `origin/main`. The head matches the prompt, and the diff matches `03-implementer.md`; the two commits after its `Commit` line only change files in `squad/work/`.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `src/Tsundoku.Server/Features/Metadata/VolumeTitleParser.cs`, `SetExpression` and its use in `Parse` | The word `Box` anywhere in a title counts as a set, even if it belongs to the name of the series and a marked number follows. Input: ISBN 9781974734627. Open Library returns the title `Blue Box, Vol. 1`; the provider returns `SeriesTitle` and `VolumeNumber` `null` (confirmed with a live request through the built provider). The title alone causes this, so every volume titled this way is affected (Open Library also lists `Blue Box, Vol. 2`, `4`, `5` and `9`), and Google Books uses the same parser. Without an earlier failure the incomplete result is cached for 30 days. The DNB is less affected, because 490 and 245 `$n` are read before the title. The rule comes from the plan, but this title names no set. | Let a title whose `Box` is directly followed by separators and a marked single number (`Blue Box, Vol. 1`) count as a volume, and keep `Box Set`, `Boxset`, `... Box 3`, `Box mit Band 24`, `Schuber`, `Sammelbox` and `Bundle` as sets. Add `Blue Box, Vol. 1` to `VolumeTitleParserTests.MarkedNumberIsRead`. |
| 2 | blocking | `src/Tsundoku.Server/Features/Metadata/Dnb/DnbRecordMapper.cs`, `MapRecord`, fallback to field 260 | The issue names publisher and date from 264/260, but nothing tests 260: no recording and no handmade record contains the field. With `GetFields("260")` changed to `GetFields("999")`, all 100 unit tests of the feature still pass. | Add a test to `DnbMetadataProviderTests` with a handmade record that has only 260 `$b` and `$c`, asserting publisher and release date. |
| 3 | note | `DnbRecordMapper.cs`, `MapRecord` (second indicator `1` of 264) and `FindReleaseDate` (263 only if its year matches) | Both conditions can be removed without a failing test. | Two more handmade records: a 264 with another second indicator (for example `4`, copyright) in front of the publication, and a 263 with a year other than the one in 264 `$c`. `CreateField` always writes the second indicator `1` and would need a parameter. |

## Previous findings

_N/A._

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 604 file(s) need formatting.`
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 450 passed, client 1169 passed, 0 failed.
- Docker is not available, so the integration tests did not run in the repository. In a copy outside it, with only `PostgreSqlFixture` changed to a temporary PostgreSQL 16, the metadata and `TsundokuDbContext` tests gave 126 passed and 1 failed; the failure is `ContainerImageTests.ImageCarriesMetadata`, which needs Docker and only matched the name filter. Not verified: PostgreSQL 19, the other integration tests and `ContainerImageTests`.
- Mutations in that copy, because the implementer never saw the tests fail. Detected: no redirects for Open Library, no preference for the earliest record, no Unicode form C, `DO NOTHING` instead of the update of a cache entry, caching after a failure. Not detected: the three in findings 2 and 3.
- DNB mapping against live data: nine searches (six manga publishers and boxes), 781 pairs of record and ISBN-13. I read a sample of the results with a number and most of those without one, and saw no wrong series or number. ISBNs shared by several volumes gave no number when the answer contained their records.
- By reading: authorization through the API group, validation of the ISBN before any request, no API key in addresses or logs, DTDs prohibited, size and time limits, migration without a trigger for a table that is not synchronized, all five decisions of `00-lead.md`, the listed deviations from the plan (all justified), concept 6.2 and 8.2, `docs/architecture.md`, `docs/operations.md`. No UI text was added and no page changed, so the layout check does not apply.
- The successful answer of Google Books is written by hand and, as in `03-implementer.md`, was not compared with a real one.

## Follow-up candidates

_None_ beyond those of `01-planner.md`.
