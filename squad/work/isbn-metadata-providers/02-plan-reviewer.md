Role: plan-reviewer
Commit: 59e9660d1ef58f22233e3f96748197ea368ccf85
Verdict: approve

## Findings

No blocking finding. The notes do not need a revision; #1 and #2 are worth settling before the implementer writes the affected code.

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | What the sources really return; No retries; `MetadataLookupService` | The DNB can answer `429` with an HTML page. The plan does not list this. The chain handles it as a failure, but the poorer result of a later source is then kept for 1 hour, so scanning the book again within that hour does not reach the DNB. The cause can be a momentary rejection instead of an outage. | 3 of my first 10 DNB requests (sequential, different ISBNs) got `429 Too Many Requests`. About 50 later requests, with and without pauses, all got `200`, so the limit could not be determined. The sandbox address may have been affected by earlier requests. | Simplest: do not cache a result when `HasFailures` is set. This also removes the second lifetime and its test. Alternatively keep the hour deliberately. Either way add `429` to the failure cases of `MetadataProviderChainTests.FailingProviderIsSkipped`. |
| 2 | note | `GoogleBooksMetadataProvider`, `OpenLibraryMetadataProvider` (number from the subtitle, title as series) | Text in front of the number in the subtitle is lost. For a spin-off, the result names the main series with a plausible but wrong volume. | One of the plan's own recordings: Open Library 9781975360306 has title `Bungo Stray Dogs`, subtitle `Beast, Vol. 4`. The rule gives series `Bungo Stray Dogs`, number 4. The table only names this recording for the missing cover, so a test could fix the wrong series as expected. | Keep the text in front of the number as part of the series (`Bungo Stray Dogs Beast`; for 9781974700523 `Demon slayer Kimetsu no yaiba`), and assert the series of both recordings. |
| 3 | note | `DnbRecordMapper`, step 7 | The step defines title, series and number of a set, but not publisher and release date. With steps 4 to 6 the set would get the date of its earliest volume among the first ten records. | 9783842007925: 16 records, 10 returned, years 2014 and 2016. 9783551731395 (box of Dragon Ball Super): five records with the numbers 6 to 10. | State it. Leaving the release date of a set empty is the safe choice. |
| 4 | note | Google Books and Open Library mapping | The plan does not say what happens when an entry has no title, although `Title` is required. For the DNB it does ("is skipped"). | `01-planner.md`, sections of both providers | Treat it like the DNB: no result from this entry. |

## Previous findings

_N/A._

## Maintainer questions

_None._

## Checked

- **Coverage:** every scope item and acceptance criterion of #33 has a place in the plan and a named test. The first criterion is proved by a unit test with recorded answers and does not depend on Docker. The search by series title is out of scope in the issue itself. #17 is closed as completed; #33 has no comments.
- **Premise, code:** confirmed by reading `MetadataOptions`, `Isbn13`, `VolumeLimits.IsbnLength`, `ApiExtensions.MapTsundokuApi` (authorization on the group), `AntiCsrfMiddleware` (also applies to `GET`), `AddTsundokuAniList`, `FakeAniListServer.ConfigureClient`, `CommandLog` with its configuration and migration, `img-src 'self' data: blob:`, and `TsundokuDbContextTests.MigrationsMatchModel`. The context without a connection is set up in `AniListLinkEndpointsTests` and `AniListCoverEndpointTests`, not in `AniListEndpointsTests`. `CapturingLoggerProvider` exists for the check that the key is not logged.
- **Premise, sources:** live requests on 2027-01-01. All DNB records the plan names are as described, including cancelled ISBNs in 020 `$z`, several 490 fields, two-digit years and the diagnostics with status `200`. Google Books answers `429` with `quota_limit_value` `0` without a key and `400` for an invalid key in the header. Open Library answers `302` or `404`; the cover address of a book without a cover returns 43 bytes with `200`. One Open Library connection was reset.
- **Mapping rules:** rough prototype over 709 distinct DNB records of six manga publishers (2014, 2019, 2022). 490 `$v` and 245 `$n` never contradicted each other, and no record had two different numbers in 490. 102 records have a number only at the end of 245 `$a`, which supports `VolumeTitleParser`; four of the listed ones are calendars ending in `2020`, which the limit of three digits excludes. The three other records with digits are sets, for which no number is right.
- **Concept:** 8.2 and 6.2 are extended in the same change. The order of the sources and the rule that the first result ends the lookup stay. Reading 245 in addition adds to 8.2 and contradicts nothing.
- **Conventions:** feature folders; the cache entry is not synchronized, so no `EntityBase`, no trigger, and `ExecuteDeleteAsync` is allowed; a migration is planned; no new environment variable; the key is never in an address or a log entry; no new UI text.
- **Tests:** the named tests fail without the change and assert values. Cache behavior has integration tests. The hand-written Google Books fixture is justified, because no answer can be recorded without a key, and is named as such.
- **Simplicity:** no new dependency or setting. Finding #1 names a possible reduction. The raw SQL for the cache entry is justified by simultaneous lookups.
- **Open questions:** none is missing. Sources, order and optional key are fixed by the concept, and the user-visible consequences (no covers for German volumes, no Google Books results without a key) are follow-up candidates.
- Nothing was built or tested, because the plan changes no code.

## Follow-up candidates

_None_ beyond those of `01-planner.md`.
