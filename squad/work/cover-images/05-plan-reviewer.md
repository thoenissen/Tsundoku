Role: plan-reviewer
Commit: 79733c3787fb7bafc330769713a6276fc6a392e7
Verdict: #17: approve; #72: approve

Reviewed plan: `04-planner.md` (first revision).

## #17

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 6 | note | Approach, table ("`Tsundoku.Shared` is not changed") and "Anti-CSRF header" | The plan updates the documentation comment of `AntiCsrfMiddleware` only. The comment of `ApiHeaders.Csrf` becomes wrong with the exception. | `src/Tsundoku.Shared/Api/ApiHeaders.cs`: "Anti-CSRF header every request to `/api` has to carry". | Correct this comment as well. |
| 7 | note | Approach, "Validation"; Tests, `CoverImageContentTests` | The plan does not spell out the WebP signature. `RIFF` alone is also the start of WAV and AVI files, and no listed test would notice a check that stops there. | WebP: `RIFF` at offset 0 and `WEBP` at offset 8. The rejected inputs listed for `CoverImageContentTests` contain no other RIFF file. | Check both parts and add a RIFF file of another kind to the rejected cases. |

### Previous findings

- #1 closed: `PUT /api/covers/{id}` takes the client's ID; repeated, conflicting, tombstoned and simultaneous uploads are defined and tested; concept 9 keeps the upload available offline.
- #2 closed: section 11 of the concept will also name the missing state change and `Cross-Origin-Resource-Policy`.
- #3 closed: `CoverApiTests` asserts `Cross-Origin-Resource-Policy` and a 404 without `Cache-Control` and `ETag`.

### Maintainer questions

_None._

### Checked

- Coverage: every criterion and scope item (download, upload, endpoint, cache headers, ETag) maps to a named test.
- Premise, read in code: `CoverImage`, its table, trigger and primary key exist; `UserProvisioningService` and `BeforeFirstSaveInterceptor` have the pattern the plan copies; `AntiCsrfMiddleware` runs before routing; the published service worker leaves `/api/` to the browser. #15 is closed.
- Premise, run on SDK 11.0.101 in a scratch program: the model gives `pk_cover_images`, the name in the migration; a supplied UUID v7 is kept and `Guid.Empty` is replaced silently; `IgnoreQueryFilters` drops the soft-delete condition; `Results.Created(uri, null)` sends 201, `Location` and no body.
- Anti-CSRF exception, run against Kestrel: `/api/covers/%2e%2e/account/me` reaches the middleware as `/api/account/me`, so it is not exempt; `..%2f` stays below `/api/covers/` and ends in 404.
- Concept: 6.1, 6.2, 9 and 11 read; the client-generated ID follows 6.1, and sending image data before the command adds to 9 without contradicting it. Q1 and Q2 are applied as recorded in `00-lead.md`.
- Conventions: no new entity, migration, setting, environment variable or UI text; stored rows are never changed; no download inside a transaction.
- Tests: rejections run without a database; storage, repeated and simultaneous uploads are integration tests; each would fail without the change.
- Simplicity: no new package; `PUT` with the client's ID made a response type unnecessary.
- Open questions: none taken silently.

### Follow-up candidates

- Agreed with the plan's candidate (unreferenced covers and the data of tombstoned ones).
- For #39: what the outbox does with a command whose cover upload is finally refused (409, 413 or 415). `series.cover_image_id` and `volumes.cover_image_id` are foreign keys, so a command that refers to a cover that was never stored cannot be saved. The outbox does not exist yet, so this run cannot settle it.

## #72

### Findings

_None._

### Previous findings

- #4 closed: `docs/architecture.md` states the steps from `CoverImageUrl` to `AddFromUrlAsync`, and `SeriesCoverIsTakenFromCache` runs them.
- #5 closed: the first recognized address of `extraLarge` and `large` is used, with a test for the fallback and for neither.

### Maintainer questions

_None._

### Checked

- Coverage: every criterion and scope item maps to a named test or a documentation change; the reuse is met at service level, since no code creates a series before #18 and #19.
- Premise: `CoverImageUrl` is set only in `AniListMediaMapper` and asserted only in `AniListClientTests`; the fixture addresses are `https://example.com`, so the listed test changes are complete. The live API and `MemoryCache` checks of `03-plan-reviewer.md` still apply, because those parts of the plan did not change; not repeated.
- Cache design: the entry is in the dictionary before the download starts, and the result is stored before the entry is removed, so a second download cannot slip in; a cancelled caller only ends its own wait.
- Concept: 6.2, 8.1, 9 and 11 read; the planned additions agree with them.
- Conventions: no entity, migration, setting or UI text; only AniList covers can be addressed.
- Tests: `RepeatedRequestsDownloadOnce`, the simultaneous and cancelled cases and `SeriesCoverIsTakenFromCache` would fail without the cache.
- Simplicity: the validation and downloader of #17 are reused; the cache needs no new package.
- Open questions: none taken silently.

### Follow-up candidates

_None._

## Whole run

- `docker info` fails here, so the integration tests run only in CI, as the plan states.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
