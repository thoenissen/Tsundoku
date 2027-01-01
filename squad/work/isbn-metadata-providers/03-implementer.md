Role: implementer
Commit: 3e985c7a60e793415be048ae75df3c33450bb719
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Metadata/*` | `IsbnMetadataResponse`, `MetadataReleaseDate`, `MetadataSource` | endpoint |
| `src/Tsundoku.Data/Entities/MetadataCacheEntry.cs`, its configuration, `TsundokuDbContext.cs`, migration `20270101124358_AddMetadataCacheEntry` | Table `metadata_cache_entries`, not synchronized, so without trigger | result cache |
| `src/Tsundoku.Server/Features/Metadata/Dnb/*` | SRU request, MARC access with text cleaning, mapping of several records | German manga via DNB |
| `.../GoogleBooks/*` | Provider with the API key in the header; `429` without a key is no result | Google Books |
| `.../OpenLibrary/*` | Provider with redirects and cover address | Open Library |
| `.../MetadataProviderChain.cs`, `MetadataLookupResult.cs`, `IMetadataProvider.cs` | Order, fallback, `HasFailures` | fallback |
| `.../VolumeNumberParser.cs`, `VolumeTitleParser.cs`, `VolumeTitle.cs`, `MetadataReleaseDateParser.cs` | Parsing shared by the providers | series and volume number |
| `.../MetadataCache.cs`, `MetadataLookupService.cs` | 30 days, only for a result with `HasFailures` not set | result cache |
| `.../MetadataEndpoints.cs`, `MetadataExtensions.cs`, `Program.cs`, `ApiExtensions.cs` | `GET /api/metadata/isbn/{isbn}` and the registrations | endpoint |
| `docs/concept.md` 6.2 and 8.2, `docs/architecture.md`, `docs/operations.md` | As planned, with the lead's decisions on caching and sets | documentation |

All five entries under `Decisions` in `00-lead.md` are implemented.

## Deviations from the plan

- `VolumeTitleParser` prefers a marked number in the subtitle to an unmarked number at the end of the title. With the planned order, the title `Kaiju No. 8` with the subtitle `Volume 3` gave the series `Kaiju No` and the number 8. Covered by `VolumeTitleParserTests.NumberInSubtitleIsRead`.
- A set named in the subtitle (`Box Set ...`) gives no number either.
- `MarcField` is a class of its own and holds the text cleaning the plan put into `MarcRecord`. Control fields stay uncleaned, because the positions in field 008 have a meaning.
- The failure "closed connection" of the chain test is a closed port (`UnreachableProviderIsSkipped`) instead of a fault of WireMock.
- `MetadataProviderTestBase` was added for the setup the provider tests share.

## Tests

New, all in `tests/Tsundoku.Server.Tests/Features/Metadata`:

- Unit (100 cases): `VolumeNumberParserTests`, `VolumeTitleParserTests`, `MetadataReleaseDateParserTests`, `DnbMetadataProviderTests`, `GoogleBooksMetadataProviderTests`, `OpenLibraryMetadataProviderTests`, `MetadataProviderChainTests`, `MetadataEndpointsTests`.
- Integration (12 cases): `MetadataLookupServiceTests`, `MetadataApiTests`.
- `Recordings/`: 13 answers saved with `curl -o` on 2027-01-01. The successful answer of Google Books is written by hand and named `GoogleBooksHandwrittenAnswer`, because Google rejects requests without a key. It has never been compared with a real answer.

The tests were written after the production code, not before it, so none of them was seen failing first. There is no bug to reproduce.

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 604 file(s) need formatting.`
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 1169 passed, server 450 passed, 0 failed.
- Docker is not available, so the integration tests did not run in the repository. Instead, a copy outside the repository ran all server tests except `PostgreSqlContainerTests` against a temporary PostgreSQL 16, with only `PostgreSqlFixture` changed in the copy: 735 passed, 11 failed. All 11 are `ContainerImageTests`, which need Docker. The 12 new integration tests passed, also in a second run.
- Not verified here: PostgreSQL 19, which the fixture uses in CI, and `ContainerImageTests`.

## Repairs

_N/A._

## Follow-up candidates

_None_ beyond those of `01-planner.md`.
