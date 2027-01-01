Role: plan-reviewer
Commit: 45148b7
Verdict: #119: approve; #120: approve; #121: approve

Finding numbers count across the run. No finding blocks; the implementer can apply the notes without a revision of the plan.

## #119

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Approach, Redirects; Tests | The plan moves the limit for the whole download into own code (one `CancellationTokenSource` for all requests), but names no test for it. An implementation that omits it would pass: the download could then take up to four times `DownloadTimeoutSeconds`. | `CoverImageDownloaderTests.TimeoutIsReported` holds the first request, so `HttpClient.Timeout` alone satisfies it. `FakeCoverServer` can only hold all responses or none. | Add a case in which each request of a redirect chain stays below the timeout and the chain as a whole exceeds it. |
| 2 | note | Approach, Redirects; Tests | Resolving a relative `Location` is planned but not tested. | `FakeCoverServer.RespondStatus` builds `new Uri(location)`, which throws for a relative address. All planned redirects are absolute. | Add one relative redirect on `archive.org` and let the fake accept it. |
| 3 | note | Tests, `CoverLoadsLikeAnImage` | The assertion compares the header with the constant the middleware sends, so it stays green if the constant itself is loosened. "Without loosening the Content Security Policy" is therefore only proved by the constant not changing in the diff. | `SecurityHeadersTests` has the same comparison and only pins `'wasm-unsafe-eval'` and `frame-ancestors 'none'`; no test names `img-src`. | Assert the literal `img-src 'self' data: blob:;` in the header. |
| 4 | note | Concept and documentation | Section 9 describes covers stored before a command only for uploads and AniList. The new `PUT` is a third, online-only way. | `docs/concept.md` 9, item "Push" | Mention it there, or leave it to #37, which introduces the flow in the client. |

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- **Coverage:** all criteria have a named test. The criteria of the endpoints are proved by integration tests, which need the database because of the metadata cache.
- **Premise, code:** read `MetadataEndpoints`, `MetadataLookupService`, `MetadataCache`, `CoverImageDownloader`, `CoverImageCache`, `CoverImageService`, `CoverEndpoints`, `AniListEndpoints`, `ApiPaths`, `AntiCsrfMiddleware` and the named tests. Types and behavior are as described. `SetVolumeCoverCommand` exists and is handled. #33 is closed.
- **Premise, redirects:** requested the `-L` covers of six ISBNs with `curl` without a `User-Agent`, as the downloader sends none. Five took the described path of two redirects (`covers.openlibrary.org`, `archive.org`, `ia*.us.archive.org`), all `https` and `image/jpeg`. The sixth (9781975360306) answered directly with the empty image of a missing cover.
- **Premise, Google Books:** three thumbnail addresses on `books.google.com` answered `200 image/jpeg` without a redirect, so the restriction to `archive.org` does not exclude them.
- **Security:** the client only supplies the ISBN and the ID. The exemption from the anti-CSRF header covers `GET` below `/api/metadata/covers` only, not the lookup or the `PUT`. The effect on the concept's reasoning (the cache can be written) is listed as a concept change.
- **Conventions:** no model change, no setting, no client code, no UI text.
- **Simplicity:** reuses the downloader, the store service and the response helpers of the AniList covers.

### Follow-up candidates

_None._

## #120

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 5 | note | Approach, consequence for the cache | The plan describes a failed cover search as temporary. With a stored but invalid or exhausted Google Books key it is permanent: every DNB result without a cover at Open Library is then never cached and asks all three sources on each lookup. Today such results are cached. | `GoogleBooksMetadataProvider.FindAsync` only treats `429` without a key as no result; any other error throws. `MetadataLookupService` does not cache with `HasFailures`. | Acceptable, because the result is still returned and each failure logs a warning. Name the case in `docs/architecture.md` next to the caching rule. |
| 6 | note | Approach, `IsbnMetadataResponse` | "Like the other DTOs in `Shared`" is not accurate: the entity DTOs and commands are records, most `*Response` types are classes. | `AniListMediaResponse`, `SystemSettingsResponse`, `CurrentUserResponse`, `SyncChangesResponse` are classes; `MetadataReleaseDate` is a record. | The change itself is fine, since copying with `with` is a sufficient reason. Do not repeat the wrong reason in a comment or the pull request. |

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- **Coverage:** the cover from both later sources, the unchanged other values, a missing cover and a failure each have a named test. The ones of the chain run without a database.
- **Premise:** `MetadataProviderChain` returns the first result today, so `MissingCoverIsTakenFromLaterProvider` fails before the change. `https://openlibrary.org/isbn/9783551756367.json` has the title, publisher and cover ID the plan names.
- **Existing tests:** the defaults of `FakeMetadataServer` (Google Books empty, Open Library `404`) are no failures, so the tests of the cache and of the API with DNB recordings keep their results. `LaterProvidersAreNotAsked` asserts exactly the rule the issue replaces; adapting it is justified.
- **Recording:** the test project copies `Recordings/**` with a wildcard; no project change is needed.
- **Cache format:** the change from class to record keeps the JSON, and the required properties still reject `{}` (`UnreadableContentIsReplaced`).
- **Concept:** the issue asks for the changed rule in 8.2. The changed caching rule is listed too.
- **Simplicity:** one loop, no new interface member, no parallel requests.

### Follow-up candidates

_None_ beyond the one in `01-planner.md`.

## #121

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 7 | note | Localization and configuration | The English text says "German National Library", while the English documentation calls the source "Deutsche Nationalbibliothek". | `docs/operations.md` (system settings), `docs/concept.md` 8.2 | Use one name, preferably "Deutsche Nationalbibliothek", so that an administrator finds the source in the documentation. |

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- **Coverage:** the hint has a test for all three states of the field. `SharedResourcesTests` in the client tests covers the resources of both languages.
- **Premise:** the markup, `GetHint` (first hint of the field) and `MissingValuesHaveNoHints` are as described; `OverriddenSettingIsLocked` and `CurrentValuesAreShown` stay valid because the new hint comes second.
- **Concept:** the row of `/settings/system` in section 10 is among the changes.
- **Simplicity:** one element and one key; `form__field` already stacks its children with a gap, so no CSS is needed.

### Follow-up candidates

_None._

## Whole run

- **Layout check:** it covers the instruction in `00-lead.md` (Chromium, stubbed API, phone and desktop width, both languages). `/settings/system` is the only page the plan changes. Playwright and Chromium exist at the named paths.
- **Baseline:** `tests/Tsundoku.Server.Tests` builds in Release without warnings at the reviewed commit. No tests were run.
- **Docker:** `docker info` fails, so the integration tests run in CI only. PostgreSQL binaries are installed, so the local attempt the plan describes is possible.
