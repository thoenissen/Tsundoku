Role: reviewer
Commit: bab3b1486c777d2d0cdc6df261d01390c66389be
Verdict: findings

## Scope

Head `bab3b1486c777d2d0cdc6df261d01390c66389be`, base `origin/main`; full review. The diff matches `06-implementer.md`; the commits after `a3da136` only touch `squad/work/`. The prompt carried no intended solution or verdict.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `src/Tsundoku.Client/Features/Series/AddSeriesPage.razor`, `#add-series-volume-count` (`type="number"`) together with `#add-series-without-cover` (`type="button"`) | An unreadable number of volumes is silently treated as "none". A number field reports text it cannot parse as an empty value, so `AddSeriesInput` never sees it and `ParseVolumeCount` returns 0. The submit button is protected by the browser's own validation, but "Create without cover" is no submit button and skips it. Reproduced in Chromium with the published client and stubbed `/api` answers: create, cover `PUT` answered with `502`, change the number of volumes to `1e`, press "Create without cover". The field shows `1e` (`validity.badInput` is `true`, `value` is empty), and the page sends only `CreateSeries` and `CreateEdition`, then opens the series. No error is shown, the volumes are missing, and the app has no other way to add them yet. With the submit button the same input is blocked. This contradicts the remark on `AddSeriesInput.VolumeCount` ("a text that is no number is reported") and the plan, which checks the input in code because browser validation alone is not reliable. | Make the text reach the check in code, for example with `type="text"` and `inputmode="numeric"`; or let "Create without cover" go through the validation of the form. bUnit passes any text to the handler, so the existing tests cannot see this: the test has to assert the markup the fix relies on, and the behavior needs a repeat of the browser check. |

## Previous findings

_N/A._

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 305 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: `Build succeeded. 0 Warning(s) 0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client `Failed: 0, Passed: 228`; server `Failed: 0, Passed: 230`.
- Integration tests: Docker is not available (`docker info` fails), so they did not run as they are in the repository. In a temporary copy of the head outside the repository, with `PostgreSqlFixture` pointed to a local PostgreSQL 16 (CI uses 19) and without the deployment tests: `Failed: 1, Passed: 156`. The failure is `PostgreSqlContainerTests.ContainerExecutesQueries`, which needs Docker. The new and changed ones passed: `SeriesIsCreatedWithCoverOfSearchResult`, `StoringCoverAgainIsHarmless`, `StoringCoverRequiresUserAndCsrfHeader`, `UnknownCoverIsRejected`, `CreateAndUpdateStoreEveryValue`. CI remains the authoritative run.
- Browser: only the scenario of finding 1, in headless Chromium. The offline events in `app.js` were read, not run; the implementer reports a manual check.

Everything else on the checklist was reviewed without a finding:

- **Criteria:** all six hold and have tests, as do both points of the issue comment and the four maintainer answers. Finding 1 is an edge case of the first criterion.
- **Plan:** the listed deviations are complete and justified.
- **Outcomes of the creation:** every row of the plan's table was followed through `CommandDispatcher`, `SyncService`, `CollectionStore` and `SyncCommandExecutor`.
- **Server:** the new endpoint requires a signed-in user and the anti-CSRF header, builds the AniList address itself, and downloads before the change sequence lock is taken.
- **Conventions:** no model change, so no migration; both resource files have the same 96 keys; no `TODO` or issue number in source.
- **Tests:** none was weakened, skipped or deleted. The moved user query in `CreateAndUpdateStoreEveryValue` keeps its assertion.
- **Documentation:** `docs/concept.md` and `docs/architecture.md` agree with the code.

## Follow-up candidates

_None_ beyond those in `04-planner.md` and `06-implementer.md`. Confirmed: `AniListCoverReference.TryParsePath` and `CoverImageService.AddFromUrlAsync` have no caller in `src/`.
