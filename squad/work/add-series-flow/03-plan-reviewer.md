Role: plan-reviewer
Commit: ea9d4f531b1350b0cdb853f9a352ac16d79955f0
Verdict: revise

Reviewed: `02-planner.md`. Nothing was built or run; every statement below comes from reading the code.

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Client, `AddSeriesPage` steps 2 and 3; test `InvalidInputIsNotSent` | The publisher has a length limit that the form neither enforces nor checks: `maxlength` is named only for the edition name, and step 3 checks only the name and the volume range. With a publisher of more than 200 characters the server applies `CreateSeries`, rejects `CreateEdition` as `Invalid`, and rejects every volume as `NotFound`. A series without an edition is then stored in the shared collection. "Try again" sends the same instances with locked values, so it fails forever. This breaks the first criterion and the maintainer's answer 1 (stored together), and the claim that a retry completes a partly processed request does not hold here. The app cannot repair it: selecting the series again opens it, and adding an edition is #23. No planned test covers it. | `EditionLimits.PublisherLength` = 200, checked by `SyncCommandValidator.AreEditionValuesValid`. `SyncCommandExecutor.ExecuteAsync` validates and commits each command separately; `SyncCommandApiTests.RejectedCommandDoesNotAffectOthers` pins that. | Limit the publisher in the form. In addition, run the existing `SyncCommandValidator.Validate` over all built commands before the cover is stored and before anything is sent; this also catches an AniList title above `SeriesLimits.TitleLength`. Add a too long publisher to `InvalidInputIsNotSent`, asserting an error and no `PUT` or `POST`. |
| 2 | note | Client, `AddSeriesPage` step 3, "any other rejection" | No answer and a definite rejection are treated alike. After a rejection such as `CoverNotFound` (the cover was removed in the meantime, possible once #74 exists) the same instances can never succeed, while the text says that trying again helps. "Choose another series" then discards the commands and can leave a partly created series behind. | `SyncCommandExecutor` does not record rejected commands, so a repeat is evaluated again and rejected for the same reason. | Offer the retry with the same instances only for a missing answer, and decide what the page says and offers after a definite rejection. |
| 3 | note | Tests, `AddSeriesPageTests` | The tests need an answer for `PUT {coverImageUrl}/{id}`, but the page generates the ID, and the stub only matches exact paths. An unmatched request gets `404`, which the client maps to `Unavailable`. The plan does not name the required change of the test infrastructure. | `StubHttpMessageHandler.SendAsync` looks up `"{method} {AbsolutePath}"` and falls back to `NotFound`. | Name the extension of `StubHttpMessageHandler`, for example a response for a path prefix. |
| 4 | note | Client, `AddSeriesCommands`; Concept | Two rules are only in the approach, not among the concept changes: an English or native title is stored as `TitleRomaji` if AniList has no romanized one, and results without any title are hidden. | The concept (6.2) lists `TitleRomaji` as required and says nothing about a missing one; `AniListMediaResponse.TitleRomaji` is nullable. | Add both rules to the concept change of 8.1 or 10. |
| 5 | note | Tests | The branch "duplicate rejected, pull failed" with the text `AddSeries.AlreadyExists` has no test. | `SeriesAddedByOtherUserIsOpened` only covers a successful pull. | Add the failed pull as a second case. |
| 6 | note | Tests, `ApiPathsTests` | The new `PUT` row passes without the change, so it proves nothing about the endpoint. It is only a guard. | `ApiPaths.IsCoverImageRequest` is `false` for every method but `GET`; a `PUT` row for `/api/anilist/covers/large/a.jpg` exists. | Drop it; `StoringCoverRequiresUserAndCsrfHeader` proves the behavior. |

## Previous findings

_N/A._

## Maintainer questions

_None._

## Checked

- Coverage: all six criteria, both points of the issue comment and the four maintainer answers of `00-lead.md` map to a part of the plan and a named test, except for finding 1. The departure from "Selecting a result creates the series" is the maintainer's decision and is stated.
- Dependencies: #16, #17 and #18 are closed (`gh api`). The issues named under Out of scope and Notes (#20, #21, #22, #23, #33, #42, #74) are open and cover what the plan says.
- Premise, server: `CreateAsync` has the two checks as described. The executor takes the change sequence lock before a handler runs. `UploadAsync` handles repeats, conflicts and races as described. `CoverImageDownloader` is cache first. `AddFromUrlAsync` has no caller in `src/`. The anti-CSRF exemption is limited to `GET`.
- Premise, client: `DispatchAsync` pulls after every answer and returns `null` without one. Repeating the same instances yields `Duplicate` for applied commands, and the projection does not add them twice. `CoverImageUrl` is a path of the app, so appending an ID works. All named existing tests and resource keys exist.
- Cover check: the query filter hides tombstones, and the check runs under the change sequence lock, so a cover cannot disappear between check and save. Covers are only soft-deleted, so the foreign key cannot fail.
- Concept: read sections 6.1, 6.2, 8.1, 9 and 10. The new endpoint, the cover stored outside the outbox, the 500 limit and the button are listed as concept changes; finding 4 is the gap. `docs/architecture.md` names the two-step list the plan replaces.
- Conventions: no model change, so no migration. Reads go through `CollectionStore`, writes through `CommandDispatcher`. `DataAccessConventionTests` forbids only `HttpClient`, `IHttpClientFactory`, `SyncClient` and `SyncService`. No new setting or secret. Every new key has `en` and `de`.
- Tests: compared the planned tests with the existing fixtures; findings 1, 3, 5 and 6. The browser events in `app.js` have no automated test, which the plan states together with the manual check.
- Simplicity: uploading the image from the browser with `PUT /api/covers/{id}` would avoid the endpoint, but transfers the image twice, loses `Source` and departs from concept 6.2. The plan's reasoning holds. `ConnectivityService` is justified by the online-only features the concept lists.
- Docker is not available here, so integration tests run in CI only.

## Follow-up candidates

_None._ The candidate of the plan (no command changes the cover of an existing series) is confirmed: `UpdateSeriesCommand` carries no cover, and no issue read for this review covers it.
