Role: implementer
Commit: f5476b31f200d7696da223525f6a0744b47b0cb1
Verdict: done

`Features` stands for `src/Tsundoku.Client/Features`. The prompt carried no solution, cause or hoped-for verdict.

## #21

### Changes

| File | What changed | Criterion |
|---|---|---|
| `Features/Series/SeriesDetailPage.razor(.cs)` | Replaces the placeholder: loading, not found, header, sections, selection mode, action bar. Only component that dispatches; blocks new commands while busy or unconfirmed, repeats unanswered instances | Status of several volumes in one action |
| `Features/Series/SeriesDetailProblem.cs`, `SeriesDetailEditor.cs` | Enums for the message and the open form | Status of several volumes in one action |
| `Features/Series/EditionSection.razor(.cs)` | One edition: name, details, grid, actions; "Select all" while selecting | Grid; scope: section per edition |
| `Features/Series/AddVolumesForm.razor(.cs)`, `AddVolumesInput.cs`, `EditionCommands.cs` (`CreateVolumes`, `GetNextNumber`) | Next volume and range | Scope: add volumes |
| `Features/Volumes/VolumeTile`, `VolumeStatusIcon`, `VolumeSelectionBar` | Tile (link or toggle), icon per status, bar with the four statuses | Grid; status in one action |
| `Features/Sync/CollectionStore.cs` | `GetEditions` is ordered by `Id` | Scope: section per edition |
| `src/Tsundoku.Client/Components/Icon.razor`, `IconName.cs` | `NotOwned`, `Wishlist`, `Received` | Grid |
| `src/Tsundoku.Client/wwwroot/css/app.css` | Grid, tiles, status colors for both themes, sticky action bar, `visually-hidden`, `form__row` | Grid is usable on a phone |
| `SharedResources.resx`, `SharedResources.de.resx` | Keys of the plan | Texts in `en` and `de` |
| `docs/concept.md` section 10, `docs/architecture.md` | As planned | Documentation |

Notes of the plan review:

| Note | Handled by |
|---|---|
| 1 | `SeriesDetailPage.GetOpenEditor` treats the form of a missing edition as closed; `FormOfDeletedEditionIsClosed` (three forms) |
| 2 | Editions in page and store tests have IDs with explicit, different timestamps |
| 3 | `_visit` is replaced when `Id` changes, and `DispatchAsync` ignores an outcome of an earlier visit; `OutcomeForOtherSeriesIsIgnored` |
| 4 | `RunningRequestBlocksFurtherCommands`, `InvalidCommandsAreNotSent`, `VolumeTileTests.NumberFollowsCulture` |
| 5 | Icon and border of a selected tile use `--color-on-primary`; contrast measured below |

### Deviations from the plan

- `HasActions` and `GetOpenEditor` are methods, not properties: as properties the build reports `IDE0032`.
- `NumberFollowsCulture` is in `VolumeTileTests`, not in the `CultureCollection`: it sets only `CultureInfo.CurrentCulture`, which does not affect tests running in parallel.

### Tests

- New: `VolumeTileTests` (6 methods), `CollectionStoreTests.EditionsAreOrderedByCreation`, `SharedResourcesTests.EveryVolumeStatusHasText` and `EverySeriesTypeHasText`, and in `SeriesDetailPageTests` every test the plan names for #21, plus `MissingCoverHasNoImage`, `RunningRequestBlocksFurtherCommands`, `FormOfDeletedEditionIsClosed`, `OutcomeForOtherSeriesIsIgnored`.
- `EveryStatusHasOwnIcon` covers the planned check for different icons separately from `TileShowsNumberAndStatus`.

**Phone layout**, measured in Chromium with the published client, stubbed `/api`, German texts, an edition with 100 volumes including a 200-character label, and a long title without spaces; light and dark:

| Width | Horizontal scrolling | Smallest tile | Columns | Selection bar bottom / navigation top |
|---|---|---|---|---|
| 320 | none | 79 x 64 | 3 | 628 / 636 |
| 390 | none | 75 x 64 | 4 | 628 / 636 |
| 1024 | none | 69 x 64 | 9 | navigation is on the left |

- The first run showed the status buttons overflowing the bar at 320 pixels; fixed in f5476b3 and measured again (no overflowing element).
- No horizontal scrolling with the range form, the edition form or the delete confirmation open either.
- Contrast of icon and border to the tile: at least 5.0:1 (light) and 6.1:1 (dark); selected tile 5.2:1 and 8.0:1.
- The bar covers about 190 of 580 visible pixels at 320 x 700, and about 355 while the message for unanswered commands is shown.

### Follow-up candidates

_None._

## #23

### Changes

| File | What changed | Criterion |
|---|---|---|
| `Features/Series/EditionInput.cs` | Renamed from `AddSeriesInput`; `FromCulture` and `FromEdition` | Multiple editions |
| `Features/Series/EditionFields.razor(.cs)` | The five fields, taken from `AddSeriesPage` and used by it | Multiple editions |
| `Features/Series/EditionCommands.cs` | `Create`, `Update`, `Delete`; `AddSeriesCommands` uses `Create` | Multiple editions with own volumes |
| `Features/Series/EditionForm.razor(.cs)` | Adds or edits an edition; keeps the version it was opened with | Multiple editions |
| `EditionSection`, `SeriesDetailPage`, `SeriesDetailEditor` | Add, edit and delete with confirmation, in place | Multiple editions |
| `app.css` | `.button--danger` | Scope: delete |
| `SharedResources.resx`, `SharedResources.de.resx` | Ten keys renamed to `EditionFields.*`, new keys of the plan | Texts in `en` and `de` |
| `docs/concept.md` section 10 | Adding, editing and deleting editions | Documentation |

Note 7 of the plan review: the preselected language is decided only in `EditionInput.FromCulture`, used by both pages; `SeriesDetailPageCultureTests`.

### Deviations from the plan

- `EditionForm` injects `CultureService` itself, so the page does not have to pass the culture through.

### Tests

- New: `EditionCommandsTests`, `SeriesDetailPageCultureTests`, and in `SeriesDetailPageTests` the six tests the plan names for #23, plus `InvalidCommandsAreNotSent`.
- `AddSeriesCommandsTests`: only the type name changed. `AddSeriesPageTests`: the stubbed server moved to `Features/Sync/CollectionServerStub`, which recognizes a repeated command by its `CommandId`; the assertions are unchanged. `AddSeriesPageCultureTests` is untouched.

### Follow-up candidates

_None._ The planner's candidate (edit and delete a series) is in `00-lead.md`.

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --force -- <changed paths>` | `Formatted 0 of 26 file(s).` |
| `dotnet tool run reihitsu-format --check` | `0 of 321 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 293 passed, server 230 passed, 0 failed, 0 skipped |

- Integration tests did not run, because Docker is not available here. None was added or changed, and the server is unchanged.
- The tests were written before the production code of each issue, but were not run against the old code: they did not compile without the new types.
- The browser script is not committed, as planned.

### Repairs

_N/A._
