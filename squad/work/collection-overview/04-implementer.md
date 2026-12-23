Role: implementer
Commit: 31290315132e16c94f5b121da398440f7682f03a
Verdict: done

## Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Sync/CollectionStore.cs` | Parameterless `GetEditions()` and `GetVolumes()`; `HasLoadFailed` and `ReportLoadFailure()` | Data from the client store only |
| `src/Tsundoku.Client/Features/Sync/SyncService.cs` | A failed pull is reported to the store | Failed load (Decisions) |
| `src/Tsundoku.Client/Features/Series/SeriesOverview.cs`, `SeriesOverviewEntry.cs`, `SeriesLanguageVolumes.cs` | Aggregation and sorting | Cover, title, languages, counts |
| `src/Tsundoku.Client/Features/Series/SeriesFilter.cs` | Search and filters; registered as scoped in `Program.cs` | Search and filters without server requests |
| `src/Tsundoku.Client/Features/Series/SeriesListPage.razor`, `.razor.cs` | The page with its loading, failed, empty, no-match and list states | All |
| `src/Tsundoku.Client/wwwroot/css/app.css` | `series-filter`, `series-list`, `series-list__item` | Phone and desktop layouts |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `.de.resx` | The twelve keys of the plan | Texts in `en` and `de` |
| `docs/concept.md` 7.1 and 10, `docs/architecture.md` | As planned | Documentation |

## Deviations from the plan

- `SeriesFilterTests`: the case "series without volumes" of `MissingVolumesAreFound` is a test of its own (`SeriesWithoutVolumesHasNoMissingVolumes`), and `UnknownTitlesDoNotMatch` was added.
- The four filter controls share one row only where at least 816 px are available (1280 px viewport); on narrower screens from 48rem on they wrap into two columns. This follows note 1 of the plan review.

## Tests

- New: `SeriesOverviewTests`, `SeriesFilterTests`, `CollectionStoreTests.LoadFailureIsReportedUntilChangesArrive`, `SharedResourcesTests.EverySeriesTypeHasText`, and all tests of the plan in `SeriesListPageTests`.
- Extended: `CollectionStoreTests.ChangesAddAndReplaceEntities` and `DeletedEntitiesAreHidden`; `MainLayoutTests.FailedLoadKeepsLayout` waits for `HasLoadFailed` with `WaitForAssertion` (note 2 of the plan review).
- The tests were written before the production code but not run against the old code; they do not compile there.

## Checks run

- `dotnet tool run reihitsu-format --force -- <changed .cs and .razor files>`: 0 of 15 files changed; `--check`: 0 of 312 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 273 passed, server 230 passed, none failed or skipped. Afterwards only the wording of one documentation comment and one sentence in `docs/architecture.md` changed; build and format check were repeated.
- Integration tests did not run: Docker is not available.
- Layout check, not committed: the published client in headless Chromium against a stubbed API, with the `style-src 'self'` policy of the server. Seven series, among them a very long title with an unbreakable word and one series without a cover.

| Viewport | Filter columns | List columns | Horizontal scrolling |
|---|---|---|---|
| 320, 360, 767 px | 1 | 1 | no |
| 768, 830 px | 2 | 1 | no |
| 1280 px | 4 | 3 | no |

  The results are the same in `en` and `de`. All controls are at least 44 px (2.75rem) high, and no list entry overflows.
- In the same browser run: `shojo`, `POKEMON`, `ふりーれん` and `frieren beyond` find their series; language and missing filter work together and are kept after visiting `/orders`; searching and filtering sent no request except for covers; a failed load shows the message, and "Try again" loads the collection.

## Repairs

_N/A._

## Follow-up candidates

_None_ beyond the one in `02-planner.md`.
