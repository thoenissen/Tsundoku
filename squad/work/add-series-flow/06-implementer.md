Role: implementer
Commit: a3da136ea9eab045d3e155ecf254458eca926bee
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Series/CreateSeriesCommand.cs`, `Features/Sync/SyncCommandError.cs`, `Features/Sync/SyncCommandValidator.cs` | `CoverImageId` on the create command, error `CoverNotFound`, an empty cover ID is `Invalid` | Unknown cover is `Rejected` |
| `src/Tsundoku.Server/Features/Series/SeriesCommandHandler.cs` | Rejects an unknown or deleted cover, assigns the cover | Unknown cover is `Rejected` |
| `src/Tsundoku.Server/Features/Covers/CoverImageService.cs`, `CoverEndpoints.cs`, `CoverUploadResult.cs` | `StoreFromUrlAsync`; storing, ID check and response mapping shared with the upload | Cover stored before the command |
| `src/Tsundoku.Server/Features/AniList/AniListEndpoints.cs` | `PUT /api/anilist/covers/{size}/{fileName}/{id}` | Cover stored before the command |
| `src/Tsundoku.Client/Features/Series/AddSeriesPage.razor(.cs)`, `AddSeriesCommands.cs`, `AddSeriesInput.cs`, `AddSeriesProblem.cs`, `AniListMediaSummary.razor(.cs)` | The flow | One flow; no duplicate; disabled while offline |
| `src/Tsundoku.Client/Features/AniList/` | `AniListSearchClient` and its result types | One flow |
| `src/Tsundoku.Client/Features/Sync/CollectionStore.cs`, `CommandProjection.cs` | `FindSeriesByAniListMediaId`; the cover is projected | No duplicate |
| `src/Tsundoku.Client/Infrastructure/Connectivity/ConnectivityService.cs`, `wwwroot/js/app.js`, `Program.cs` | Online state of the browser | Disabled while offline |
| `src/Tsundoku.Client/Features/Series/SeriesListPage.razor` | "Add series" button | Page can be reached |
| `src/Tsundoku.Client/wwwroot/css/app.css` | Result list, summary, checkbox row, frameless `fieldset`; `.form__actions` wraps and has a gap, because it can hold two buttons | One flow |
| `src/Tsundoku.Shared/Localization/SharedResources(.de).resx` | The 33 keys of the plan, texts unchanged | Texts in `en` and `de` |
| `docs/concept.md` (6.2, 8.1, 9, 10), `docs/architecture.md` | As planned | Documentation |

## Deviations from the plan

All small and internal:

- `MaxVolumeCount` and the checks of the entered values are in `AddSeriesInput`, not in `AddSeriesCommands`.
- The number of volumes is bound as text and parsed in code. Bound as a number, Blazor replaces a text it cannot parse by the previous number.
- `AniListMediaSummary` (new component) shows cover, titles and format in the result list and above the form.
- `AddSeriesProblem` (new enum) holds the outcome of the last attempt.
- `EditionLanguageFollowsCulture` is in its own class `AddSeriesPageCultureTests`, because the collection attribute applies to a class.
- The user ID query of `CreateAndUpdateStoreEveryValue` moved into a helper, because the method exceeded the length limit `RH2008`; its assertions are unchanged.

If the user leaves the page after pressing "Create series" while the cover is being stored, the commands are still sent; the page only does not navigate. The plan did not state this.

## Tests

Client: all tests of the plan exist under the planned names, except `FindSeriesByAniListMediaId`, covered by `CollectionStoreTests.SeriesIsFoundByAniListMediaId`. Additional tests in `AddSeriesPageTests`: `BlankTextIsNotSearched`, `SkippingCoverAppliesToOneAttempt` (lead's decision), `LeftPageDoesNotNavigate`. `AddSeriesCommandsTests.EveryValueIsTakenOver` and `SeriesIsCreatedWithEditionAndVolumes` assert every series value with an entered number of volumes that differs from AniList's (3 and 12).

Server: `AniListCoverEndpointTests` (`StoringWithOtherIdentifierIsRejected`, `OtherPathCannotBeStored`, `FailedDownloadIsNotStored`); integration: `AniListApiTests` (`SeriesIsCreatedWithCoverOfSearchResult`, `StoringCoverAgainIsHarmless`, `StoringCoverRequiresUserAndCsrfHeader`), `SyncCommandApiTests` (`UnknownCoverIsRejected`, extended `CreateAndUpdateStoreEveryValue`).

The production code was written alongside the tests, not strictly after them. To check that the page tests can fail, six mutations of `AddSeriesPage.razor.cs` were tried and reverted; each made at least one test fail: navigating after disposal, keeping the cover ID after `Unavailable`, skipping the command validation, dropping the unconfirmed commands, deciding by the result instead of the store, and removing the offline guard of the creation.

## Checks run

- `dotnet tool run reihitsu-format --force -- src tests`; `--check`: `0 of 305 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"`: client 228 passed, server 230 passed, none failed.
- Integration tests: Docker is not available, so they did not run in the repository. In a temporary copy outside the repository, whose `PostgreSqlFixture` pointed to a local PostgreSQL 16 (CI uses 19), 156 of 157 passed, including all new ones. The one failure is `PostgreSqlContainerTests.ContainerExecutesQueries`, which needs Docker. The deployment tests were left out. That run used the server code of commit `4380a35`, which has not changed since. CI remains the authoritative run.
- Browser: the published build in headless Chromium with stubbed `/api` answers, German at 390 px in light and English at 1100 px in dark. Search, notice and disabled controls after switching the browser offline and their return online, preselected language, retry after a cover failure with a new ID, order of the requests and opening the series worked as planned. This covers the events in `app.js`.

## Repairs

_N/A._

## Follow-up candidates

- `AniListCoverReference.TryParsePath` has no caller in `src/`, only tests; the documentation that named it as part of the flow is replaced. The same applies to `CoverImageService.AddFromUrlAsync`, which the plan leaves for #33.
