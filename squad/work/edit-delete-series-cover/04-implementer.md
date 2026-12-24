Role: implementer
Commit: 269bd37 (#83 is 5220780, #78 is 269bd37)
Verdict: #78: done; #83: done

## #78

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Series/SetSeriesCoverCommand.cs` (new), `Sync/SyncCommand.cs`, `Sync/SyncCommandValidator.cs` | New command `SetSeriesCover` with a required, nullable cover ID; the empty ID is invalid | Add, replace, remove |
| `src/Tsundoku.Shared/Features/Covers/CoverLimits.cs`, `VolumeDetailPage.razor(.cs)` | `MaxImageMegabytes` defined once and used by both pages (note 2 of the plan review) | - |
| `src/Tsundoku.Server/Features/Series/SeriesCommandHandler.cs`, `Sync/SyncCommandExecutor.cs` | `SetCoverAsync`; cover check shared with `CreateAsync` through `IsCoverMissingAsync` | Add, replace, remove; unknown cover rejected |
| `src/Tsundoku.Server/Features/AniList/AniListEndpoints.cs` | `GET /api/anilist/media/{id:int}`; mapping of `AniListException` shared with the search | Cover from AniList |
| `src/Tsundoku.Client/Features/AniList/AniListSearchClient.cs`, `CoverStoreStatus.cs` | `StoreCoverOfMediaAsync`: lookup, then the existing `StoreCoverAsync` | Cover from AniList |
| `src/Tsundoku.Client/Features/Sync/CommandProjection.cs` | Projects the command | Add, replace, remove |
| `src/Tsundoku.Client/Features/Sync/CollectionPage.cs` | Remark of `PrepareAndSubmitAsync` only; behavior unchanged | - |
| `src/Tsundoku.Client/Features/Series/SeriesCoverForm.razor(.cs)` (new), `SeriesDetailPage.razor(.cs)`, `SeriesDetailEditor.cs`, `SeriesDetailProblem.cs`, `SeriesCommands.cs` | "Change cover" opens the form in the header card; upload, AniList, remove; four new problems; `CoverNotFound` shows `NotSaved`; `GetControls` contains whether there is a cover | Add, replace, remove |
| `SharedResources.resx`, `SharedResources.de.resx` | The four keys of the plan | `en` and `de` |
| `docs/concept.md` (6.2, 8.1, 9, 10), `docs/architecture.md` | As planned, including the list of online-only features and the `503` / `502` answers (note 1) and the action within the cover form (note 4) | - |

`UpdateSeriesCommand` still carries no cover; only its summary now says so.

### Deviations from the plan

- The connection and timeout cases of `FailedLookupIsReported` are a test of their own, `UnansweredLookupIsReported`.
- Added beyond the plan: `SeriesCommandsTests.SetCoverRefersToSeries`.
- `CoverChosenBeforeLeavingIsAssigned` and `CoverChosenBeforeOpeningOtherSeriesIsAssigned` are theories over both sources, upload and AniList.

### Tests

- Client: `CommandProjectionTests.SeriesCoverIsAssignedReplacedAndRemoved`; `SyncCommandSerializationTests.CoverMustBeMentioned` (now a theory over both commands); `SyncCommandValidatorTests` and `SyncTestData` extended; `AniListSearchClientTests`: `CoverOfMediaIsStored`, `MissingCoverOfMediaIsUnavailable`, `FailedLookupIsReported`, `UnansweredLookupIsReported`; `SeriesDetailPageTests`: all 13 cover tests named in the plan, plus "Change cover" as a case of `DoubleTapOnCancelDoesNotAddVolume` (note 3) and `FormOfSeriesHidesOtherActions`.
- Server: `AniListEndpointsTests`: `MediaIsReturned`, `UnknownMediaIsNotFound`, and the rate limit and failure tests as theories over both endpoints.
- Server, integration, **not run here**: `SyncCommandApiTests.SeriesCoverIsAssignedReplacedAndRemoved`, `UnknownCoverOfExistingSeriesIsRejected`, and the command added to `EveryCommandTypeIsHandled`, `ChangeOfDeletedEntityIsRejectedAndLogged`, `ChangeOfUnknownEntityIsRejected`.
- With the `IsLocked` check temporarily removed from `UseAniListCoverAsync`, `DoubleTapDoesNotLoadAniListCover` failed and all other client tests passed; the check was restored.

### Repairs

_N/A._

### Follow-up candidates

_None._

## #83

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Series/SeriesInput.cs`, `SeriesForm.razor(.cs)`, `SeriesCommands.cs` (all new) | Form with the six editable values, based on the version with which it was opened | Values can be changed |
| `src/Tsundoku.Client/Features/Series/DeleteSeriesConfirmation.razor(.cs)` (new) | Confirmation with the title and the numbers of editions and volumes | Deletion after a confirmation |
| `SeriesDetailPage.razor(.cs)`, `SeriesDetailEditor.cs` | Header card with the summary and below it the open form or the buttons; `LeaveAfterDeletion`; `LoadingIndicator` while the deletion runs | Both |
| `src/Tsundoku.Client/wwwroot/css/app.css` | Space below the summary in `.series-header` | - |
| `SharedResources.resx`, `SharedResources.de.resx` | The 18 keys of the plan | `en` and `de` |
| `docs/concept.md` (10) | `/series/{id}` edits and deletes the series | - |

### Deviations from the plan

- `SyncCommandApiTests.DeletedSeriesCanBeAddedAgain` was left out, as decided in `00-lead.md`. `SyncCommandApiTests.DuplicateAniListMediaIdIsRejected` covers the server side.

### Tests

- New: `SeriesCommandsTests`, `SeriesInputTests`, `AddSeriesPageTests.DeletedSeriesCanBeAddedAgain`, `SharedResourcesTests.EveryPublicationStatusHasText`.
- `SeriesDetailPageTests`: `SeriesIsEdited`, `SeriesEditIsBasedOnVersionShown`, `InvalidSeriesIsNotSent`, `SeriesIsDeletedAfterConfirmation`, `RunningDeletionShowsLoadingIndicator`, `UnansweredDeletionOpensCollection`, `UnansweredDeletionOfStoredSeriesIsRepeated`, `UnansweredSeriesEditIsRepeated`, `DoubleTapDoesNotDeleteSeries`, `DoubleTapOnEditSeriesDoesNotSave`, `FormOfSeriesHidesOtherActions`; "Edit series" and "Delete series" as cases of `DoubleTapOnCancelDoesNotAddVolume` (note 3).

### Repairs

_N/A._

### Follow-up candidates

_None_ beyond the one recorded in `00-lead.md`.

## Whole run

- The tests of each issue were written before its production code; until then the test projects did not compile, because the new types were missing.
- `dotnet tool run reihitsu-format --check`: `0 of 356 file(s) need formatting.`
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --filter "Category!=Integration"`: client `Failed: 0, Passed: 526, Skipped: 0`; server `Failed: 0, Passed: 235, Skipped: 0`
- Not run: the tests with `Category=Integration`, because Docker is not available. They compile. The server side of `SetSeriesCover` (handler and database) is therefore unproven until CI runs.
- Not checked: the page was not opened in a browser, so the layout of the header card is only covered by its markup tests. AniList itself was not contacted; the endpoint was tested against the stubbed server.
- No migration, setting or dependency was added.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
