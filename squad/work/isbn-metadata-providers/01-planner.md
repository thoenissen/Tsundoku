Role: planner
Commit: a7af1a9d6cf9b5c94420da3604308c1d85ca8b69
Verdict: plan ready

## Goal

A signed-in client can ask the server for the metadata of an ISBN with `GET /api/metadata/isbn/{isbn}` and gets title, series, volume number, publisher, release date and cover address from the first free source that knows the book (DNB, then Google Books, then Open Library). Results are kept in the database, so the same ISBN is not requested from the sources again. No page changes: #37 builds the assignment of unknown ISBNs on this endpoint. Because no page changes, the layout check in the maintainer's run instruction does not apply.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A German manga ISBN is resolved via DNB including series and volume number | `DnbMetadataProvider`, `DnbRecordMapper` | `DnbMetadataProviderTests.SeriesAndNumberAreRead` with recorded DNB answers (unit); `MetadataApiTests.GermanMangaIsResolved` through the whole application (integration) |
| Fallback to the next provider when a provider has no result | `MetadataProviderChain` | `MetadataProviderChainTests.ProviderWithoutResultIsSkipped` (unit, WireMock) |
| Fallback to the next provider when a provider fails | `MetadataProviderChain` | `MetadataProviderChainTests.FailingProviderIsSkipped` (unit, WireMock: status 500, unreadable body, SRU diagnostics, closed connection), `.SlowProviderIsSkipped` |
| Scope: optional API key of Google Books from the system settings | `GoogleBooksMetadataProvider` with `IOptionsMonitor<MetadataOptions>` | `GoogleBooksMetadataProviderTests.ApiKeyIsSentAsHeader`, `.RejectedRequestWithoutKeyIsNoResult` |
| Scope: Open Library including cover URL | `OpenLibraryMetadataProvider` | `OpenLibraryMetadataProviderTests.EditionIsMapped`, `.EditionWithoutCoverHasNoCoverUrl` |
| Scope: result cache in the database (TTL) | `MetadataCacheEntry`, `MetadataCache`, `MetadataLookupService` | `MetadataLookupServiceTests` (integration) |
| Scope: endpoint | `MetadataEndpoints` | `MetadataApiTests` (integration), `MetadataEndpointsTests.InvalidIsbnIsRejected` (unit) |
| Code, comments and documentation are in English | whole change | review |
| `reihitsu-format` applied, build without warnings, tests added and passing | whole change | final check of the reviewer |

## Approach

### What the sources really return

Checked on 2027-01-01 with live requests from this sandbox (all three hosts are reachable). The DNB figures come from 2,827 distinct records of manga publishers from 2005, 2014, 2019, 2022 and 2026, 2,568 of them with an ISBN-13, and a throwaway prototype of the rules below.

- **DNB, series and number.** Only 769 of the 2,568 records carry a number in 490 `$v`. Another 1,192 carry the series in 245 `$a` and the number in 245 `$n` (example 9783753945811: `$a Frieren - nach dem Ende der Reise $n 15`, no 490/8xx). Another 372 only have it at the end of 245 `$a` (example 9783755508809: `Chainsaw Man 24`). 800/830 never added a number that 490 lacked. Reading only the fields the issue names would miss most German manga.
- **DNB, several 490 fields.** 9783551756367 has `Skypia` (no `$v`), `One piece $v 26` and `Action` (no `$v`). The first field is not the right one; the one with a number is.
- **DNB, several records per ISBN.** 9783551756367 returns a 2023 reprint and the 2003 original; 9783551717696 returns a reprint that also carries the ISBN of a box, and the original. 9783842007925 is a box: 16 records, all with this ISBN in 020 `$a`, with the volume numbers 6 to 15 in the first ten.
- **DNB, wrong ISBNs.** `num=` also matches 020 `$z` (cancelled ISBN): 9783000000003 returns nine unrelated books.
- **DNB, text.** Nearly all records are in Unicode form D (`u` + U+0308). Leading articles are wrapped in U+0098/U+009C (example 9783964332295). `$n` and `$p` can carry a statement after ` / ` (`26. $p Abenteuer auf der Insel Gottes / [Textbearb.: ...]`).
- **DNB, dates.** 264 `$c` occurs as `2019`, `[2020]`, `(2005)`, `Juni 2026`, and as a two-digit remainder (`23`, `19`) while 008 positions 7-10 hold `2023`, `2019`. Announced books have the month in 263 as `YYYYMM`. There is never a day.
- **DNB, errors.** An invalid query is answered with `200` and a `<diagnostics>` element in the namespace `http://www.loc.gov/zing/srw/`.
- **Google Books without a key** is rejected for every request with `429`; the error names `quota_limit_value: "0"` for the shared project of anonymous requests. A request with an invalid key in the header `X-goog-api-key` is answered with `400 API key not valid`, so the header is accepted in place of the query parameter.
- **Open Library** answers a known ISBN with `302` to `/books/OL...M.json` on the same host and an unknown one with `404`. An edition without a cover has no `covers` array; the cover address by ISBN then returns a 43-byte GIF with `200`. Connections were reset in some requests.

### Shared (`src/Tsundoku.Shared/Features/Metadata`)

- `IsbnMetadataResponse`: `Isbn`, `Source`, `Title` (required); `SeriesTitle`, `VolumeNumber` (`decimal?`), `Publisher`, `ReleaseDate` (`MetadataReleaseDate?`), `CoverImageUrl` (all optional). `CoverImageUrl` is the `https` address at the source; the documentation comment says that the browser cannot load it because of the Content Security Policy.
- `MetadataReleaseDate`: `Year`, `Month?`, `Day?`. Most sources only know a year or a month. A `DateOnly` would invent a day, and `Volume.ReleaseDate` drives the pre-order rule.
- `MetadataSource`: `Dnb`, `GoogleBooks`, `OpenLibrary`, with `JsonStringEnumConverter` like the other enums.

### Server (`src/Tsundoku.Server/Features/Metadata`)

**`IMetadataProvider`**

```csharp
MetadataSource Source { get; }
Task<IsbnMetadataResponse?> FindAsync(string isbn, CancellationToken cancellationToken); // null: the source does not know the ISBN
```

Failures leave the provider as exceptions. They are caught in one place, the chain.

**`MetadataProviderChain`** gets `IEnumerable<IMetadataProvider>` and asks one after another until one returns a result. It treats `HttpRequestException`, `JsonException`, `XmlException`, `InvalidDataException` and an `OperationCanceledException` that does not come from the caller as a failure of the provider: log a warning with the source and go on. The cancellation of the caller is passed on. It returns `MetadataLookupResult` (`Metadata`, `HasFailures`). `HasFailures` is set when a provider asked before the result, or any provider if there is no result, has failed.

**No retries.** The next provider is the answer to a failure, and somebody waits with a book in their hand. Each provider has a client timeout of 10 seconds including the body, so a lookup takes at most 30 seconds.

**`VolumeNumberParser`** reads a number from a designation (`490 $v`, `245 $n`): cut at ` /`, skip a leading word such as `Band`, `Bd.`, `Vol.`, `Buch` and brackets, take the first number with at most one decimal (`.` or `,`). A range or list (`1-8`, `1+2`, `1 & 2`) and text without a number give no number. `Bd.29.2022` gives 29, `9. Buch` gives 9.

**`VolumeTitleParser`** splits a title into series and number, for all three providers:

1. a number behind `Band`, `Bd.`, `Vol.` or `Volume`, also with text behind it (`My Hero Academia, Vol. 1`, `Kaiju No. 8 – Band 15 mit Dekorama`, `..., Vol. 1 (comic)`);
2. otherwise a number of up to three digits at the end (`Chainsaw Man 24`, `SPY 2.5`).

Separators between series and number are trimmed. A range gives nothing, and neither does a title that names a set (words ending in `schuber` or `sammelbox`, and the words `Box`, `Boxset`, `Bundle`): `Chainsaw Man Schuber mit Band 12-24` and `... Schuber mit Band 24` are not volumes. It is a heuristic; #37 lets the user confirm the proposal.

**`MetadataReleaseDateParser`** reads `2018-07-03`, `2018-07`, `2018`, `[2020]`, `June 2003`, `August 4th, 2015`, `Jul 03, 2018`, `Juni 2026`, with English and German month names independent of the culture of the process. Anything else, including a two-digit year, gives nothing. An impossible month or day is dropped and the year kept.

**`Dnb/DnbMetadataProvider`**: base address `https://services.dnb.de`, request as in the concept. Parse with an `XmlReader` with `DtdProcessing.Prohibit` and no resolver. A `diagnostics` element or a missing `searchRetrieveResponse` root is an `InvalidDataException`.

**`Dnb/MarcRecord`** wraps one `record` element and gives access to fields and subfields. It removes U+0098/U+009C, normalizes to form C and trims, so no other class sees raw text.

**`Dnb/DnbRecordMapper`** maps the records to one result:

1. Keep only records with the ISBN in 020 `$a` (separators ignored). None left: no result.
2. Series and number per record, first match wins: the first 490 with `$a` and a number in `$v`; the first 800 with `$t` and a number in `$v`; the first 830 with `$a` and a number in `$v`; 245 `$a` with a number in `$n`; `VolumeTitleParser` on 245 `$a`. Without a number there is no series either: a 490 without one is usually a genre line of the publisher (`Action`, `Boys love`).
3. Title: 245 `$p` if present, otherwise 245 `$a`, both cut at ` / `. A record without a title is skipped.
4. Publisher: `$b` of the first 264 with second indicator `1`, otherwise of 260.
5. Release date: `$c` of the same field. If it only has a year or nothing, take the month from 263 if it is `YYYYMM` and the year matches or is missing. Without a year, use 008 positions 7-10 if they are four digits.
6. Several records: one with a number before one without, then the earliest year, then the order of the answer. The earliest record is the original edition, so the release date is not the one of a reprint.
7. If the records name different numbers, the ISBN belongs to a set: return the series title as title and series, and no number.

**`GoogleBooks/GoogleBooksMetadataProvider`** with protocol classes in `GoogleBooks/Protocol`: base address `https://www.googleapis.com`, `books/v1/volumes?q=isbn:{isbn}`. The key goes into the header `X-goog-api-key` (`TryAddWithoutValidation`), read per request from `IOptionsMonitor<MetadataOptions>`, never into the address, which ends up in logs and exceptions. Only an item whose `industryIdentifiers` contain the ISBN-13 counts, because the search can return other books. Title, publisher and `publishedDate` from `volumeInfo`; series and number with `VolumeTitleParser` from the title, otherwise from a marked number in the subtitle with the title as series. Cover from `imageLinks.thumbnail`, with `https` instead of `http`. **A `429` without a configured key is no result instead of a failure:** it is the permanent state described above, and as a failure it would turn every unknown ISBN into an error and keep every Open Library result out of the long cache. A `429` with a key is a failure.

**`OpenLibrary/OpenLibraryMetadataProvider`** with its protocol class: base address `https://openlibrary.org`, `isbn/{isbn}.json`, `404` is no result. This client follows redirects (at most 3), the other two do not. Title, first publisher, `publish_date`; series and number as for Google Books (example 9781974700523: title without number, subtitle `Kimetsu no yaiba. Volume 1`). The `series` array is ignored because its format varies. Cover `https://covers.openlibrary.org/b/isbn/{isbn}-L.jpg` only if `covers` contains a positive ID.

**`MetadataCache`** (uses `TsundokuDbContext`, `TimeProvider`):

- `FindAsync(isbn)`: entry with `ExpiresAt` in the future. Content that can no longer be deserialized (`JsonException`) counts as not cached, so a later change of the response needs no migration.
- `StoreAsync(metadata, lifetime)`: first delete all expired entries with `ExecuteDeleteAsync` (allowed, the entity is not synchronized), then write with one `INSERT ... ON CONFLICT (isbn) DO UPDATE` through `ExecuteSqlAsync`, so two simultaneous lookups of one ISBN cannot fail.

**`MetadataLookupService.FindAsync(isbn)`**: cache, then chain, then cache. A result is kept for 30 days, or for 1 hour if `HasFailures` is set, so an outage of the DNB does not pin a poorer result for a month. A lookup without a result is not cached: announced volumes appear at the DNB at any time.

**`MetadataEndpoints.MapMetadataEndpoints`**: `GET /api/metadata/isbn/{isbn}`, mapped in `ApiExtensions.MapTsundokuApi`, so it needs a signed-in user and the anti-CSRF header like every endpoint.

| Answer | When |
|---|---|
| `200` | result |
| `400` | `Isbn13.IsValid` is false; no source is asked |
| `404` | every provider has answered and none knows the ISBN |
| `502` | no result, and at least one provider has failed |

**`MetadataExtensions.AddTsundokuMetadata`**, called in `Program.cs` after `AddTsundokuAniList`: typed clients (`AddHttpClient<DnbMetadataProvider>` and so on, timeout 10 seconds, `MaxResponseContentBufferSize` 1 MB, `User-Agent: Tsundoku`), and the three as `IMetadataProvider` in the order of the chain through `AddTransient<IMetadataProvider>(provider => provider.GetRequiredService<DnbMetadataProvider>())`. Tests then redirect a client with `AddHttpClient<DnbMetadataProvider>(client => client.BaseAddress = ...)` as `FakeAniListServer.ConfigureClient` does.

## Data and migrations

- New entity `MetadataCacheEntry` in `Tsundoku.Data`: `Isbn` (primary key, `VolumeLimits.IsbnLength`, never generated), `Content` (text, the serialized `IsbnMetadataResponse`), `ExpiresAt` (`DateTimeOffset`, indexed for the cleanup). Like `CommandLog` it does not derive from `EntityBase`: clients never see it. The content is one JSON text because the entry is only read and written as a whole.
- `MetadataCacheEntryConfiguration`, `DbSet<MetadataCacheEntry> MetadataCacheEntries`.
- Migration `AddMetadataCacheEntry`. No change-sequence trigger, because the table is not synchronized.

## Localization and configuration

No new resource keys, no new settings. `Metadata:GoogleBooksApiKey` already exists with its settings page and encryption; this change is its first reader.

## Concept and documentation

- `docs/concept.md` 8.2: endpoint with its answers; fallback also on failure; where series and number come from at the DNB (490/800/830, then 245); Google Books currently rejects every request without a key, which counts as no result; what the release date can contain; cache lifetimes (30 days, 1 hour after a failure, no caching without a result); `CoverImageUrl` is the address at the source, and DNB results have none.
- `docs/concept.md` 6.2: row `MetadataCacheEntry` (`Isbn`, `Content`, `ExpiresAt`), and that it is not synchronized and has no common fields.
- `docs/architecture.md`: new section "Metadata" after "AniList": chain, one place for failures, no retries, the key in the header, `MarcRecord` as the only place for raw DNB text, the cache.
- `docs/operations.md`, list of settings: one sentence that Google Books is only asked successfully with an API key, and that lookups work without it through the other two sources.

## Tests

Recorded answers go to `tests/Tsundoku.Server.Tests/Features/Metadata/Recordings/` and are copied to the output directory (`Content` with `CopyToOutputDirectory` in the project file). Save them with `curl -o`, never through an editor, because control characters and form D must survive. Address for the DNB: `https://services.dnb.de/sru/dnb?version=1.1&operation=searchRetrieve&query=num%3D<isbn>&recordSchema=MARC21-xml`; for Open Library follow the redirect.

| Recording | Proves |
|---|---|
| DNB 9783551756367 | 490 with number among others, two records, two-digit year: series `One piece`, 26, `Carlsen Manga!`, 2003 |
| DNB 9783753945811 | 245 `$n`: `Frieren - nach dem Ende der Reise`, 15, 2026 |
| DNB 9783755508809 | number in the title, month from 263: `Chainsaw Man`, 24, 2027-04 |
| DNB 9783755508793 | box: title, no series, no number |
| DNB 9783842007925 | set ISBN in several volumes: `Blood lad`, no number |
| DNB 9783964332295 | article marks removed: title `Der brutal rebellierende Krieger`, series `Ex-Arm`, 4 |
| DNB 9783000000003 | only the record with the ISBN in `$a` counts |
| DNB 9781974700523 | no records |
| DNB query `foo%3D1` | diagnostics |
| Open Library 9781421582696, 9781974700523, 9781975360306 | number in the title, number in the subtitle, edition without cover |
| Google Books, any request without key | real `429` |

**Google Books results cannot be recorded here**, because every request without a key is rejected. Write that fixture by hand from the public format of the API (`items[].volumeInfo` with `title`, `subtitle`, `publisher`, `publishedDate`, `industryIdentifiers`, `imageLinks.thumbnail`) and name it so that it is not mistaken for a recording.

All in `tests/Tsundoku.Server.Tests/Features/Metadata`; keep theories to about five rows:

- `FakeMetadataServer`: WireMock server for the three providers with one path prefix or port each, recording the requests; modeled on `FakeAniListServer`.
- `VolumeNumberParserTests`, `VolumeTitleParserTests`, `MetadataReleaseDateParserTests`: the forms listed above, including those that must give nothing, and the date parser under the culture `de`.
- `DnbMetadataProviderTests`: the DNB rows of the table; the requested address; the title and publisher are in form C (`9783755506706` or a small handmade record); `Title` is cut at ` / `; a document with a DTD and diagnostics are failures; 800 and 830 are used when 490 has no number (handmade, no real record was found).
- `GoogleBooksMetadataProviderTests`: mapping with `https` cover; an item with another ISBN is ignored; an answer without `items` is no result; the key is in the header and not in the address; no header without a key; `429` without a key is no result, with a key a failure; an invalid key (`400`) is a failure.
- `OpenLibraryMetadataProviderTests`: the rows of the table; the redirect is followed; `404` is no result.
- `MetadataProviderChainTests`: order and stop at the first result (later providers get no request); no result leads to the next one; failures lead to the next one; a timeout leads to the next one (shortened client timeout); `HasFailures` in the cases result after failure, result without failure, no result with and without failure; cancellation of the caller is passed on; the warning names the source and no log entry contains the API key.
- `MetadataEndpointsTests` (unit, like `AniListEndpointsTests`, with a context that is not connected): `InvalidIsbnIsRejected` with `400` and no request to any source.
- `MetadataLookupServiceTests` (integration, `FakeTimeProvider`): second lookup sends no request; lookup after 30 days does; after a failure it does after 1 hour; no result is not cached; unreadable content is replaced; expired entries of other ISBNs are deleted; two simultaneous lookups of one ISBN both succeed.
- `MetadataApiTests` (integration, like `AniListApiTests`): `GermanMangaIsResolved` with enum names in the JSON, `404`, `502`, `401` without a sign-in, and that a key saved through the system settings is used.
- `TsundokuDbContextTests.MigrationsMatchModel` covers the migration without a change.

Docker is not available here, so the integration tests only run in CI. PostgreSQL 16 binaries are in `/usr/lib/postgresql/16/bin`; the implementer can use a temporary instance to try the migration and the SQL of the cache by hand, without changing the test fixture.

## Out of scope

- Search by series title (#46), named by the issue.
- Every page, the assignment of ISBNs and the texts for the answers of the endpoint (#37).
- Serving and storing the covers of the sources (see follow-up candidates).
- Rate limiting of the endpoint (#48).

## Open questions

_None._

## Notes

- #17 is closed, so the dependency is met. Nothing of its code is used here, because the issue only asks for the cover address.
- The concept says that the providers are asked until one returns a result. The plan keeps that: a DNB result is not completed from the other sources. German volumes therefore have no cover address, even where Open Library has one (9783551756367).
- Improved parsing rules only reach an already cached ISBN when its entry expires.
- The statement about Google Books without a key rests on requests from this sandbox on one day. The limit belongs to Google's shared project and not to the caller, so it should be the same elsewhere. If Google lifts it, requests without a key work without a change.
- Open Library reset some connections during the checks. That is a failure of the provider and leads to `502` if no source has a result; a second lookup asks again.

## Revision

_N/A._

## Follow-up candidates

- **Show and store the covers of the metadata lookup.** `CoverImageUrl` points to the source, but the Content Security Policy only allows images of the own host, and the server must not take a cover address from a client. #37 needs endpoints like the ones for AniList (`GET` and `PUT /api/anilist/covers/...`) if it is to show the cover or create a volume with it. `CoverImageDownloader` does not follow redirects, while `covers.openlibrary.org` answers with `302` to `archive.org`, so this needs a decision. Could be added to the scope of #37.
- **Covers for German volumes.** DNB results carry none. Completing them from Open Library or Google Books would change the rule in concept 8.2 that the first result ends the lookup.
- **Text of the Google Books key on the system settings page.** It says "API key (optional)" / "API-Schlüssel (optional)", but without a key Google Books currently never returns a result. A hint in both languages would tell the administrator.
