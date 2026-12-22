Role: planner
Commit: 4b189ee0e60b0a1cd6706787ecdf344532976335
Verdict: open questions

The plan is complete and written for the recommended answers. Each open question says what changes in the plan if the maintainer picks another option.

## #21

### Goal

`/series/{id}` is a placeholder today. It will show the series (cover, titles, type, link to AniList) and one section per edition with a grid of all volumes, whose tiles show the number and the status by color and icon. The user can open a volume, select several volumes and set their status with one tap, add the next volume with one tap, and add a range of volumes at once.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Status of multiple volumes can be changed in one action | Selection mode plus `VolumeSelectionBar`: one tap on a status dispatches one `SetVolumeStatusCommand` per selected volume in one request | `SeriesDetailPageTests.StatusOfSelectedVolumesIsChangedInOneRequest` |
| Grid is usable on a phone | Auto-filling CSS grid without a fixed column count, tiles at least 4rem x 4rem, long labels clipped, action bar kept above the bottom navigation | Layout cannot be measured by bUnit. `VolumeTileTests` proves the markup (native link or button, accessible name with the status). The implementer measures the layout in a browser, see `Tests` |
| Code, comments and documentation are in English | All files except `SharedResources.de.resx` | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | Commands in `AGENTS.md` | CI and the reviewer's final run |
| All new UI texts exist in `en` and `de` | Keys below | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages`, `PlaceholdersMatchInAllLanguages`, `KeysUsedInComponentsExist`; new `EveryVolumeStatusHasText`, `EverySeriesTypeHasText` |

Scope items without an own criterion: header (`HeaderShowsSeries`), one section per edition (`EditionsHaveOwnVolumeGrids`), tile content (`VolumeTileTests`), add next and multiple volumes (`NextVolumeIsAdded`, `MissingVolumesOfRangeAreAdded`), navigation to the volume (`VolumeTileTests.TileLinksToVolume`).

### Approach

The server, the commands, `CommandProjection` and the validator already support everything (`CreateVolumeCommand`, `SetVolumeStatusCommand`). This issue changes the client only.

**`Features/Sync/CollectionStore.cs`**

- `GetEditions` returns the editions "in no particular order" today. Order them by `Id` (UUID v7, so by creation), as `GetVolumes` already does for its tie-breaker. Otherwise sections could change places after a reload. Update the documentation comment.

**`Features/Volumes` (new, reused by the volume detail page later)**

- `VolumeStatusIcon.razor(.cs)`: parameter `Status`; renders `Icon` with the icon of the status.
- `VolumeTile.razor(.cs)`: parameters `Volume`, `IsSelecting`, `IsSelected`, `OnToggled`.
  - Normal mode: `<a href="volumes/{id}">`. Selection mode: `<button type="button" aria-pressed="true|false">`.
  - Text: `Label` if it is not blank, otherwise the number without trailing zeros in the current culture (`2.5` / `2,5`). Use `Number.ToString("0.############################", CultureInfo.CurrentCulture)`; the default `ToString()` keeps the scale (`1.0`).
  - The localized status is part of the accessible name (visually hidden text) and of `title`, because color and icon alone are not accessible.
- `VolumeSelectionBar.razor(.cs)`: parameters `Count`, `OnStatusSelected` (`EventCallback<VolumeStatus>`), `OnCancelled`. Shows the number of selected volumes, one button with icon and text per `VolumeStatus` (disabled at 0), and Cancel.

**`Components/Icon.razor`, `IconName.cs`**: add `NotOwned`, `Wishlist`, `Received`. The status `Ordered` uses the existing `Orders` icon.

**`Features/Series`**

- `SeriesDetailPage.razor(.cs)` replaces the placeholder. It injects `CollectionStore`, `CommandDispatcher` and (for #23) `CultureService`; `DataAccessConventionTests` forbids `HttpClient`, `SyncClient` and `SyncService`.
  - It subscribes to `CollectionStore.Changed` (`InvokeAsync(StateHasChanged)`) and unsubscribes in `Dispose`, as `AddSeriesPage` does with `ConnectivityService.Changed`.
  - States: store not loaded → heading `Pages.Series` and `LoadingIndicator`; loaded but no such series → heading `Pages.Series`, a text and a link to `series`; otherwise the series with `TitleRomaji` as heading and page title.
  - Header: reuse the `media-summary` CSS classes. Cover from `api/covers/{CoverImageId}` or the empty cover box; `TitleEnglish` and `TitleNative` when present and different; `SeriesType.{Type}`; link `https://anilist.co/manga/{AniListMediaId}` (AniList also lists novels there) with `target="_blank" rel="noopener noreferrer"`. `AniListMediaSummary` is bound to a search result and stays as it is.
  - **The page is the only component that dispatches.** Children only raise callbacks. `DispatchAsync(IReadOnlyList<SyncCommand>)`:
    1. returns if `_isBusy` or `_unconfirmedCommands != null`; checked in code, because the `disabled` attribute alone is no guard;
    2. validates every command with `SyncCommandValidator`; if one is invalid, sends nothing, shows `NotSaved` and keeps the open form;
    3. dispatches. `null` → keep the same instances in `_unconfirmedCommands`, show `Unconfirmed` with a "Try again" button that dispatches exactly these instances, and keep form and selection. An answer → clear `_unconfirmedCommands`, close the form, end the selection, and show `Incomplete` if any result is `Rejected`.
  - Why unconfirmed commands are kept: the server does not check for duplicate volume numbers, so a second "add volume" with a new ID after a lost answer would create the volume twice. Same pattern as `AddSeriesPage`, described in `docs/architecture.md`.
  - A `fieldset` (class `fieldset`) around all controls is disabled while busy or unconfirmed. Links stay usable. Message and retry button are outside this fieldset, in the bar at the bottom, so they are visible at every scroll position.
  - State of open forms is held by the page (`_editor` of the enum `SeriesDetailEditor { None, AddVolumes, ... }` and `_editorEditionId`), so a successful repeat closes them as well. Only one form is open at a time; the other actions are hidden meanwhile.
  - Selection: `_isSelecting` and a set of volume IDs across all editions of the page. The effective selection is always intersected with the volumes in the store, because another user can delete one. Every selected volume gets a command with the version shown, also if it already has the status: the user's intent must win over a change that has not been received yet.
  - When `Id` changes while the component stays alive (jump in the browser history), reset selection, form, problem and unconfirmed commands in `OnParametersSet`.
- `SeriesDetailProblem.cs`: enum `None`, `NotSaved`, `Unconfirmed`, `Incomplete`.
- `EditionSection.razor(.cs)`: one edition: name as `h2`, a detail line (language, publisher, special edition), the grid or a text if it is empty, and the actions. In selection mode the actions are replaced by "Select all", which selects all volumes of this edition. `@key` on sections and tiles.
- `EditionCommands.cs` (static): `CreateVolumes(Guid editionId, IEnumerable<decimal> numbers)` returns the `CreateVolumeCommand`s.
- **Next volume:** `floor(highest number) + 1`, or 1 without volumes. The button names the number ("Add volume 13").
- `AddVolumesInput.cs` and `AddVolumesForm.razor(.cs)`: fields "from" (prefilled with the next number) and "to"; text fields with `inputmode="numeric"` for the reason given in `AddSeriesPage.razor`. Valid: whole numbers, `0 <= from <= to`, at most 500 numbers (the existing `MaxVolumeCount`). Compute the size of the range without integer overflow. Numbers the edition already has are skipped; if none is left, the form says so and sends nothing.

All four statuses are offered in the bar, including `Ordered`: concept 7.1 lists them, `SetVolumeStatusCommand` accepts them, and nothing requires an order.

**`wwwroot/css/app.css`**

- `.volume-grid`: `grid-template-columns: repeat(auto-fill, minmax(4rem, 1fr))`, gap 0.5rem. `.volume-tile`: `min-height: 4rem`, `min-width: 0`, text clipped to two lines.
- One modifier class per status with custom properties for the light and the dark theme; text keeps `--color-text`, icon and border carry the status color with a contrast of at least 3:1 to the tile. `NotOwned` uses the muted color and a dashed border.
- A selected tile is filled with `--color-primary` / `--color-on-primary`, so the selection does not depend on a thin outline.
- `.action-bar`: `position: sticky`, `bottom` above `--bottom-nav-height` plus `--safe-bottom` on phones and near 0 from 48rem on; the four status buttons in two columns on phones.
- `.visually-hidden` helper class. No inline `style` attributes (Content Security Policy).

### Data and migrations

_None._

### Localization and configuration

New keys in `SharedResources.resx` and `SharedResources.de.resx`; no settings.

| Key | en | de |
|---|---|---|
| `Common.Cancel` | Cancel | Abbrechen |
| `SeriesType.Manga` | Manga | Manga |
| `SeriesType.LightNovel` | Light novel | Light Novel |
| `VolumeStatus.NotOwned` | Not owned | Nicht vorhanden |
| `VolumeStatus.Wishlist` | Wishlist | Wunschliste |
| `VolumeStatus.Ordered` | Ordered | Bestellt |
| `VolumeStatus.Received` | Received | Erhalten |
| `SeriesDetail.OpenAniList` | View on AniList | Auf AniList ansehen |
| `SeriesDetail.NotFound` | This series is not part of the collection. | Diese Serie ist nicht Teil der Sammlung. |
| `SeriesDetail.BackToCollection` | Back to the collection | Zurück zur Sammlung |
| `SeriesDetail.NoEditions` | This series has no editions yet. | Diese Serie hat noch keine Ausgaben. |
| `SeriesDetail.NoVolumes` | This edition has no volumes yet. | Diese Ausgabe hat noch keine Bände. |
| `SeriesDetail.SelectVolumes` | Select volumes | Bände auswählen |
| `SeriesDetail.SelectAll` | Select all | Alle auswählen |
| `SeriesDetail.SelectedCount` | {0} selected | {0} ausgewählt |
| `SeriesDetail.SetStatus` | Set status | Status setzen |
| `SeriesDetail.AddNextVolume` | Add volume {0} | Band {0} hinzufügen |
| `SeriesDetail.AddVolumes` | Add several volumes | Mehrere Bände hinzufügen |
| `SeriesDetail.VolumesFrom` | From volume | Von Band |
| `SeriesDetail.VolumesTo` | To volume | Bis Band |
| `SeriesDetail.AddVolumesHint` | Volumes that already exist are skipped. | Bereits vorhandene Bände werden übersprungen. |
| `SeriesDetail.VolumeRangeInvalid` | Enter whole numbers in ascending order, at most {0} volumes at once. | Gib ganze Zahlen in aufsteigender Reihenfolge ein, höchstens {0} Bände auf einmal. |
| `SeriesDetail.VolumesExist` | All of these volumes already exist. | Alle diese Bände sind bereits vorhanden. |
| `SeriesDetail.Add` | Add | Hinzufügen |
| `SeriesDetail.NotSaved` | The change could not be saved. | Die Änderung konnte nicht gespeichert werden. |
| `SeriesDetail.Unconfirmed` | It is not certain that everything was saved. Try again; nothing will be applied twice. | Es ist nicht sicher, dass alles gespeichert wurde. Versuche es erneut; es wird nichts doppelt ausgeführt. |
| `SeriesDetail.Incomplete` | Not everything could be saved, because the entry was deleted in the meantime. | Es konnte nicht alles gespeichert werden, weil der Eintrag inzwischen gelöscht wurde. |

`SeriesDetail.SetStatus` is the accessible name of the group of status buttons.

### Concept and documentation

- `docs/concept.md` section 10, row `/series/{id}`: describe the header, the selection mode across editions, that any status can be set, adding the next volume, and adding a range (existing numbers are skipped, at most 500 at once). Keep read state and ordering, which later issues add.
- `docs/architecture.md`, "Commands that depend on each other": `SeriesDetailPage` keeps unanswered commands in the same way as `AddSeriesPage`, because volume numbers are not unique on the server.

### Tests

All in `tests/Tsundoku.Client.Tests`, none needs the database.

- `Features/Sync/CollectionServerStub.cs` (new helper, no test class): the stubbed server of `AddSeriesPageTests` (stored `CollectionState`, answers to commands and changes, rejecting by function) moved out so both page test classes use it. It must recognize a repeated command by its `CommandId`; the current code compares entity IDs, which would report every status change as a duplicate. The assertions of `AddSeriesPageTests` stay unchanged.
- `Features/Sync/CollectionStoreTests`: `EditionsAreOrderedByCreation`: editions received in reverse order are returned by `Id`.
- `Features/Volumes/VolumeTileTests` (new):
  - `TileShowsNumberAndStatus` (theory over all statuses): number, status text, and a different modifier class and icon per status.
  - `LabelReplacesNumber`: label shown; a blank label falls back to the number; `1.0` is shown as `1`, `2.5` as `2.5`.
  - `TileLinksToVolume`: link `volumes/{id}` in normal mode.
  - `TileIsToggleWhileSelecting`: a button with `aria-pressed`, no link, click raises `OnToggled`.
- `Features/Series/SeriesDetailPageTests` (new):
  - `HeaderShowsSeries`: cover path, titles without repetition, type, AniList link; no `img` without a cover.
  - `PageWaitsForCollection`: loading indicator before the first pull, series after it without a new navigation.
  - `UnknownSeriesIsReported`: unknown and deleted series.
  - `EditionsHaveOwnVolumeGrids`: two editions, each section with only its own volumes in ascending order; an edition without volumes shows the text.
  - `StatusOfSelectedVolumesIsChangedInOneRequest`: three volumes selected across two editions; exactly one request with three `SetVolumeStatusCommand`s with the right IDs, versions and status; an unselected volume keeps its status; tiles show the new status; selection ends.
  - `AllVolumesOfEditionCanBeSelected`: other editions are not selected.
  - `VolumeDeletedInMeantimeIsNotSelected`: count and commands ignore it.
  - `NextVolumeIsAdded` (theory): no volumes → 1; highest 2 → 3; highest 2.5 → 3.
  - `MissingVolumesOfRangeAreAdded`: volumes 1 and 3 exist, range 1 to 4 creates 2 and 4 in one request.
  - `InvalidRangeIsNotSent` (theory): blank, text, fraction, negative, descending, 501 numbers, `0` to `2147483647`, only existing numbers; expected text, no request.
  - `UnansweredCommandsAreRepeated`: the server applies the commands but the answer is lost and the pull fails; controls are disabled; "Try again" sends equal commands; the volume exists once; the form is closed.
  - `RejectedCommandsAreReported`: `Incomplete` is shown, and the tile shows the stored state.
  - `OtherSeriesResetsPage`: a changed `Id` ends the selection.
- `Localization/SharedResourcesTests`: `EveryVolumeStatusHasText`, `EverySeriesTypeHasText`.
- `Features/PageTests`: unchanged; it renders the page with an empty store and expects the heading `Series`.
- **Phone layout (manual, result into the implementer's handover):** Chromium and Playwright are installed in the sandbox (`/opt/pw-browsers`, `/opt/node22/bin/playwright`). Serve the built client, answer `/api` requests with stubs, use an edition with 100 volumes including one with a 200-character label, and check at 320 and 390 pixels width: no horizontal scrolling, every tile at least 44 x 44 pixels, the selection bar not covered by the bottom navigation, both themes. The script is not committed.

### Out of scope

- Read state avatars and ordering from the selection, as the issue says.
- Badge "pre-ordered" (#27) and the content of `/volumes/{id}` (#22), which stays a placeholder behind the links.
- Volumes with a fractional number: they are created as whole numbers and changed on the volume page (#22).
- Disabling the page while offline: concept 9 lists the online-only features and this page is not one of them. Until the outbox exists (#39), a change made offline is undone and reported with "Try again".

### Open questions

1. **How are several volumes selected?**
   - A (recommended): a button "Select volumes" switches the page to selection mode. Outside of it a tap opens the volume; in it a tap selects, across all editions, and "Select all" marks an edition. It costs one extra tap but avoids accidental changes and works the same with touch, mouse and keyboard.
   - B: a permanent checkbox on every tile. No mode, but two small targets per tile, so larger tiles and fewer of them on a phone.
   - C: long press starts the selection. No extra button, but hard to discover, and it collides with the context menu of links.
   - Effect on the plan: B removes `_isSelecting` and changes `VolumeTile`; C needs JavaScript for the gesture.
2. **How are several volumes added?**
   - A (recommended): a range "from / to", prefilled with the next number; existing numbers are skipped. Gaps, for example after deleting a volume, can be filled, and an edition can start at any number.
   - B: a count ("add 5 more"), always after the highest number. One field less, but gaps cannot be filled.
   - Effect on the plan: B replaces the two fields of `AddVolumesInput` by one and drops the skipping. The one-tap button "Add volume N" exists in both.

### Notes

- The dependency #19 is closed. `/series` lists no series until #20 is done, so in this state the page is reached after creating a series, by selecting an existing one on `/series/new`, or by its address.
- If the first pull fails, `CollectionStore.IsLoaded` stays `false` and the page keeps showing the loading indicator until a later pull succeeds. #40 adds repeated pulls.
- A bulk change is not atomic: every command has its own result (concept 9).

### Revision

_N/A._

### Follow-up candidates

_None._

## #23

### Goal

The series page also manages editions. The user can add another edition with its volumes 1 to n, edit name, language, publisher and the special edition flag, and delete an edition with all its volumes after a confirmation.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A series can hold multiple editions with independent volume lists | Client: "Add edition" on the series page and one section per edition. The server already supports it | `SeriesDetailPageTests.EditionIsAddedWithVolumes`, `EditionsHaveOwnVolumeGrids` (#21), `EditionIsDeletedAfterConfirmation`; existing integration test `SyncCommandApiTests.DeletingEditionDeletesVolumes` (the other edition keeps its volume) |
| Code, comments and documentation are in English | As in #21 | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | As in #21 | CI and the reviewer's final run |
| All new UI texts exist in `en` and `de` | Keys below | Existing `SharedResourcesTests` |

Scope items: edit (`EditionIsEdited`), delete with confirmation and soft delete of the volumes (`EditionIsDeletedAfterConfirmation`; `EditionCommandHandler.DeleteAsync` already tombstones the volumes, and `CommandProjection.DeleteEdition` mirrors it).

### Approach

Client only; `CreateEditionCommand`, `UpdateEditionCommand` and `DeleteEditionCommand` exist with handlers, validation and projection.

**Share the edition form with `/series/new`** instead of copying five fields, their validation and their texts:

- Rename `AddSeriesInput` to `EditionInput` (same members) and add a static `FromEdition(EditionDto)`.
- `EditionFields.razor(.cs)` (new): the five fields taken from `AddSeriesPage.razor`, with parameters `Input`, `IdPrefix`, `ShowErrors`, `HasVolumeCount`. `AddSeriesPage` uses it with the prefix `add-series`, so its element IDs, its behavior and the assertions of its tests stay the same.
- `EditionCommands.cs` (from #21) gets `Create(Guid seriesId, EditionInput input)` (edition, then volumes 1..n), `Update(EditionDto edition, EditionInput input)` and `Delete(EditionDto edition)`. `AddSeriesCommands.Create` calls the first one instead of its own copy. Trimming and "blank publisher becomes `null`" live there once.

**Series page**

- `SeriesDetailEditor` gets `AddEdition`, `EditEdition`, `DeleteEdition`.
- `EditionForm.razor(.cs)` (new): form around `EditionFields` with Save and Cancel, for adding (with volume count) and editing (without). It opens in place: for editing in the section of the edition, for adding below the last one. When adding, the language of the user interface is preselected as on `/series/new`; the volume count starts empty.
- When editing, the form keeps the `EditionDto` it was opened with and uses its version as `BaseVersion`. An update replaces all four values, so a change made by another user in the meantime must be recognized as a conflict and logged. It must not take the version current at the time of saving.
- Deleting shows the confirmation in the section, with the name and the number of volumes, a button that deletes, and Cancel. No `window.confirm`.
- All writes go through `DispatchAsync` of the page (#21), including validation, repeat and messages. "Add edition" is hidden in selection mode and while another form is open.
- The last edition can be deleted; the page then shows `SeriesDetail.NoEditions` and "Add edition".

**CSS:** a `.button--danger` modifier based on `--color-error` / `--color-on-error`.

### Data and migrations

_None._

### Localization and configuration

Rename these keys in both files, because their texts are no longer specific to adding a series (texts unchanged): `AddSeries.EditionName`, `EditionNameHint`, `EditionNameInvalid`, `Language`, `Publisher`, `PublisherInvalid`, `SpecialEdition`, `VolumeCount`, `VolumeCountHint`, `VolumeCountInvalid` → `EditionFields.Name`, `NameHint`, `NameInvalid`, `Language`, `Publisher`, `PublisherInvalid`, `SpecialEdition`, `VolumeCount`, `VolumeCountHint`, `VolumeCountInvalid`. The detail line of a section uses `EditionLanguage.*` and `EditionFields.SpecialEdition`.

| New key | en | de |
|---|---|---|
| `Common.Save` | Save | Speichern |
| `SeriesDetail.AddEdition` | Add edition | Ausgabe hinzufügen |
| `SeriesDetail.EditEdition` | Edit edition | Ausgabe bearbeiten |
| `SeriesDetail.DeleteEdition` | Delete edition | Ausgabe löschen |
| `SeriesDetail.DeleteEditionQuestion` | Delete the edition "{0}" with all its volumes ({1})? This cannot be undone. | Ausgabe „{0}“ mit allen Bänden ({1}) löschen? Das kann nicht rückgängig gemacht werden. |

No settings.

### Concept and documentation

- `docs/concept.md` section 10, row `/series/{id}`: add, edit and delete editions; adding creates volumes 1..n (at most 500 at once); deleting asks first and deletes the volumes as well.

### Tests

In `tests/Tsundoku.Client.Tests/Features/Series`:

- `SeriesDetailPageTests`:
  - `EditionIsAddedWithVolumes`: second edition with 3 volumes; one request with `CreateEditionCommand` followed by three `CreateVolumeCommand`s of the new edition; the new section shows 1 to 3, the first edition keeps its own volumes; the form is closed.
  - `EditionIsEdited`: fields prefilled, no volume count; one `UpdateEditionCommand` with trimmed values; the section shows them; volumes unchanged.
  - `EditIsBasedOnVersionShown`: another user's change arrives while the form is open; the entered values stay, and `BaseVersion` is the version at opening.
  - `InvalidEditionIsNotSent` (theory): blank name, too long publisher, volume count 501; text at the field, no request.
  - `EditionIsDeletedAfterConfirmation`: the first click sends nothing and shows name and number of volumes; Cancel sends nothing; confirming sends one `DeleteEditionCommand`; section and volumes are gone, the other edition stays.
  - `EditionDeletedInMeantimeIsReported`: update rejected with `Deleted` → `Incomplete` is shown.
- `EditionCommandsTests` (new): `Create`, `Update` and `Delete` carry every value, trim, turn a blank publisher into `null`, and pass `SyncCommandValidator`.
- `AddSeriesCommandsTests`: only the renamed type; assertions unchanged. `AddSeriesPageTests` and `AddSeriesPageCultureTests`: assertions unchanged, which proves the shared fields.

No new integration test: the server does not change, and `SyncCommandApiTests` covers creating, updating and deleting editions (`CreateAndUpdateStoreEveryValue`, `DeletingEditionDeletesVolumes`).

### Out of scope

- Restoring a deleted edition; concept 9 says a deletion stands.
- Editing or deleting the series itself (see follow-up candidates) and changing its cover (#78).

### Open questions

1. **Where are the forms for adding and editing an edition?**
   - A (recommended): in place on the series page. The volumes stay in view, no new route, and the concept's route table keeps its structure.
   - B: own pages (`/series/{id}/editions/new`, `/editions/{id}`). More room on a phone and the back button closes the form, but two more routes and a navigation for changing four fields.
   - Effect on the plan: B moves `EditionForm` into two pages; fields, commands and texts stay.

### Notes

- #23 depends on #21, which is implemented in the same run. Implement #21 first.

### Revision

_N/A._

### Follow-up candidates

- **Edit and delete a series in the app.** `UpdateSeriesCommand` and `DeleteSeriesCommand` exist with handlers, projection and tests, but no page uses them, and no open issue covers it (#20, #21, #22, #23 and #78 do not mention it). A series added by mistake can only be emptied by deleting its editions, and `AniListMediaId` keeps it from being added again as a new one.

## Whole run

- Order: #21, then #23, on the same page; each can be its own commit. The rename to `EditionInput` can come first to avoid touching files twice.
- Baseline at the commit above: `dotnet test -c Release --filter "Category!=Integration"` passes (client 229, server 230). Docker is not available here, so integration tests run in CI only; this plan adds and changes none.
- No migration, no new dependency, no new setting, no server change.
- The handover contains no decision taken over from the prompt; the prompt carried no solution or verdict.
