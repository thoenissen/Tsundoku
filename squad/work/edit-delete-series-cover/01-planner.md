Role: planner
Commit: 58c5b28838ba4bb203d352e110010ea55c301c8a
Verdict: #78: open questions; #83: plan ready

The plan for #78 is written for the recommended option of its one open question. If the maintainer picks another option, only the parts marked **(Q1)** change.

Suggested order: #83 first, because it restructures the header card of the series page, then #78.

## #78

### Goal

A user can give an existing series a cover, replace it and remove it on `/series/{id}`. The cover is either an uploaded file or the cover AniList has for the linked medium. The change is saved at once, as on the page of a volume. Editing the other values of the series never touches the cover.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A cover can be added to a series that has none, replaced and removed | `SetSeriesCoverCommand`, `SeriesCommandHandler.SetCoverAsync`, projection, `SeriesCoverForm` on the page | `SyncCommandApiTests.SeriesCoverIsAssignedReplacedAndRemoved`; `CommandProjectionTests.SeriesCoverIsAssignedReplacedAndRemoved`; `SeriesDetailPageTests`: `UploadedCoverIsAssigned`, `ReplacedCoverHasNewIdentifier`, `CoverIsRemoved`, `AniListCoverIsAssigned` |
| Changing the other values keeps the cover | `UpdateSeriesCommand` stays without a cover (already holds) | `SyncCommandApiTests.CommandsKeepAssignedCovers` and `CommandProjectionTests.ChangesKeepCover` (exist, stay unchanged); `SeriesDetailPageTests.SeriesIsEdited` (#83) |
| An unknown cover ID is rejected | Check in `SetCoverAsync`, answered with `Rejected` / `CoverNotFound` | `SyncCommandApiTests.UnknownCoverOfExistingSeriesIsRejected`; `SeriesDetailPageTests.RejectedCoverIsReported` |
| English, formatter, warnings, tests | Whole run | Final checks of the run |
| All new UI texts in `en` and `de` | See *Localization* | `SharedResourcesTests` (exist) |

### Approach

**Shared contract and server: same pattern as `SetVolumeCoverCommand`**

- Add `src/Tsundoku.Shared/Features/Series/SetSeriesCoverCommand.cs`: `sealed record SetSeriesCoverCommand : SyncCommand` with `required Guid? CoverImageId`. `required` makes a command without the value malformed instead of removing the cover. A separate command rather than a shared one for volumes and series, because every command names the type of its entity.
- `SyncCommand`: `[JsonDerivedType(typeof(SetSeriesCoverCommand), "SetSeriesCover")]`, after `DeleteSeries`.
- `SyncCommandValidator.AreValuesValid`: `CoverImageId != Guid.Empty`.
- `SeriesCommandHandler.SetCoverAsync`: series missing or deleted → `Unavailable`; cover not stored or deleted → `Rejected(CoverNotFound)`; else assign and return `Changed`. `CreateAsync` has the same cover check, so extract it into one private method of the handler.
- `SyncCommandExecutor.HandleAsync`: one more case.
- `CommandProjection.Apply`: one more case that uses `Change(state.Series, ...)`, with the comment the volume case has.
- **(Q1)** `AniListEndpoints`: add `GET /api/anilist/media/{id:int}`, which calls the existing, so far unused `AniListClient.GetMediaAsync`. Answers: 200 with `AniListMediaResponse`, 404 if AniList does not know the medium, otherwise the same 503 with `Retry-After` / 502 as the search. Extract the mapping of `AniListException` from `SearchAsync` into a private method both use.
  Reason for a lookup by ID: the file name of an AniList cover cannot be derived from the media ID, and searching by title is unreliable as soon as #83 lets users change titles.

**Client services**

- **(Q1)** `AniListSearchClient.StoreCoverOfMediaAsync(int mediaId, Guid id) : Task<CoverStoreStatus>`: requests the medium, then calls the existing `StoreCoverAsync` with its `CoverImageUrl`. The lookup answers 404, or the medium has no `CoverImageUrl` → `Unavailable`, nothing is stored. Any other failure of the lookup (status, connection, timeout, unusable JSON; the same exceptions `SearchAsync` catches) → `Failed`. Update the summary of the class.
- Upload: the existing `CoverClient.UploadAsync`, unchanged.

**Page (`Features/Series`)**

- `SeriesDetailEditor`: add `EditCover`. The header card gets a button "Change cover" next to the buttons of #83. It opens the form in the place of the buttons, so the page keeps its rule of at most one open form.
- Add `SeriesCoverForm.razor(.cs)`. It only raises events; the page does the work. Parameters: `HasCover`, `IsLocked`, `OnFileChosen` (`InputFileChangeEventArgs`), `OnAniListSelected` **(Q1)**, `OnRemoved`, `OnCancelled`. Content:
  - the file button with hint, as in `VolumeDetailPage.razor` (`InputFile` with the ID `series-detail-cover`, same `accept`),
  - "Use cover from AniList" **(Q1)**, disabled while `IsLocked` or offline,
  - "Remove cover", only if there is a cover, disabled while `IsLocked`,
  - "Cancel".
- **(Q1)** `SeriesCoverForm` injects `ConnectivityService`, subscribes to `Changed` and unsubscribes in `Dispose` (pattern: `AddSeriesPage`). While offline it shows `Common.OnlineOnly` *below* the buttons, so that no button moves when the notice disappears. Only the AniList button is disabled: concept 9 lists AniList as online-only, but not the upload.
- `SeriesDetailPage`:
  - `UploadCoverAsync`: like `VolumeDetailPage.UploadCoverAsync` (ignore a cancelled chooser, new UUID v7 per attempt, `PrepareAndSubmitAsync`).
  - `UseAniListCoverAsync` **(Q1)**: returns at once while `IsLocked`; otherwise `PrepareAndSubmitAsync` with `StoreCoverOfMediaAsync`.
  - Both capture the `SeriesDto` before the preparation starts and must not read page state inside it, because the user may have left the page or opened another series by then.
  - Remove: `SubmitAsync([SeriesCommands.SetCover(series, null)])`.
  - `GetControls` additionally contains `Series?.CoverImageId != null`, which decides whether "Remove cover" is shown.
- `CollectionPage.PrepareAndSubmitAsync`: behavior unchanged. Its remark says that a preparation is never started by a tap that could be the second one of a double tap. The AniList button breaks this assumption, so change the remark: a page that starts a preparation with a tap checks `IsLocked` itself. The explicit check is needed in addition to `disabled`, because a second tap can arrive before the rendering (same reason as in `SubmitAsync`).
- `SeriesCommands.SetCover(SeriesDto, Guid?)` in the class #83 adds.
- `SeriesDetailProblem`: add `CoverRefused`, `CoverNotUploaded`, `CoverUnavailable` **(Q1)** and `CoverNotLoaded` **(Q1)** with a case each in `ProblemText`. After these failures the form stays open, so the user can try again.
- `ShowOutcome`, step `Answered`: a result with `CoverNotFound` leads to `NotSaved`, because the text of `Incomplete` blames a deleted entry. Extend the documentation of `NotSaved`, which so far only describes invalid input.

### Data and migrations

_None._ `Series.CoverImageId` with its foreign key exists.

### Localization and configuration

No settings. Reused, as the page of a volume already reuses `SeriesDetail.*`: `VolumeDetail.UploadCover`, `ReplaceCover`, `RemoveCover`, `CoverHint`, `CoverRefused`, `CoverNotUploaded`; `Common.OnlineOnly`, `Common.Cancel`.

| New key | en | de |
|---|---|---|
| `SeriesDetail.ChangeCover` | Change cover | Cover ändern |
| `SeriesDetail.UseAniListCover` **(Q1)** | Use cover from AniList | Cover von AniList verwenden |
| `SeriesDetail.CoverUnavailable` **(Q1)** | AniList does not provide a usable cover for this series at the moment. | AniList stellt für diese Serie derzeit kein verwendbares Cover bereit. |
| `SeriesDetail.CoverNotLoaded` **(Q1)** | The cover could not be loaded from AniList. Please try again in a moment. | Das Cover konnte nicht von AniList geladen werden. Bitte versuche es in Kürze erneut. |

### Concept and documentation

- `docs/concept.md`
  - 6.2: the cover of a series also has a command of its own (`SetSeriesCover`). `PUT /api/anilist/covers/...` is also used for an existing series.
  - 8.1 **(Q1)**: `GET /api/anilist/media/{id}` with its answers. The stored cover is no longer only used when creating a series.
  - 9: `SetSeriesCover` in the list of commands. The sentence that the AniList cover belongs to "the online-only flow that adds a series" also covers taking it for an existing series.
  - 10, `/series/{id}`: the cover can be uploaded, taken from AniList, replaced and removed; it is saved immediately, also if the user leaves the page in the meantime.
- `docs/architecture.md`
  - *AniList*: how an existing series gets its AniList cover (lookup by ID, then the same two steps).
  - *Covers*, upload: `SetSeriesCoverCommand` besides `SetVolumeCoverCommand`.
  - *Client data layer*: `PrepareAndSubmitAsync` does not regard the lock, so a page that starts it with a tap checks `IsLocked`.

### Tests

`tests/Tsundoku.Client.Tests`

- `SyncTestData.CreateCommandsOfEveryType`: add the command. This covers serialization, validation and `EveryCommandTypeIsSupported`.
- `SyncCommandSerializationTests.CoverMustBeMentioned`: turn into a theory over `SetVolumeCover` and `SetSeriesCover`.
- `SyncCommandValidatorTests`: add the command to the cases that already contain `SetVolumeCoverCommand` (empty identifier invalid, `null` valid).
- `CommandProjectionTests.SeriesCoverIsAssignedReplacedAndRemoved`: only the cover and the version change; repeating the command has no effect.
- `AniListSearchClientTests` **(Q1)**: `CoverOfMediaIsStored` (GET for the medium, then PUT with the ID), `MissingCoverOfMediaIsUnavailable` (404; no `CoverImageUrl`; no PUT sent), `FailedLookupIsReported` (502, 503, connection, timeout, unusable body → `Failed`, no PUT sent).
- `SeriesDetailPageTests` (helpers for choosing a file and delaying requests exist in `VolumeDetailPageTests`):
  - `UploadedCoverIsAssigned`: the command carries the uploaded ID, the series ID and the version shown; the header shows the image; the form closes.
  - `ReplacedCoverHasNewIdentifier`; `CoverIsRemoved`; `CancelledFileChooserChangesNothing`.
  - `RefusedCoverIsNotAssigned`, `FailedUploadIsReported`: text shown, no command sent, form still open.
  - `AniListCoverIsAssigned`; `MissingAniListCoverIsReported`; `FailedAniListCoverIsReported` **(Q1)**.
  - `AniListCoverIsDisabledWhileOffline`: notice and disabled button, upload still enabled **(Q1)**.
  - `DoubleTapDoesNotLoadAniListCover`: a second tap right after opening the form sends neither GET nor PUT **(Q1)**. `DoubleTapDoesNotRemoveCover`.
  - `CoverChosenBeforeLeavingIsAssigned` and `CoverChosenBeforeOpeningOtherSeriesIsAssigned`: the command refers to the original series.
  - `RejectedCoverIsReported`: `CoverNotFound` shows "The change could not be saved." and the previous cover.

`tests/Tsundoku.Server.Tests`

- `SyncCommandFactory`: add a method for the command.
- `SyncCommandApiTests` (integration): `SeriesCoverIsAssignedReplacedAndRemoved`; `UnknownCoverOfExistingSeriesIsRejected` (unknown and deleted cover, previous cover and version kept, other commands applied); add the command to `EveryCommandTypeIsHandled` (the base version of the following `DeleteSeries` rises to 3), `ChangeOfDeletedEntityIsRejectedAndLogged` and `ChangeOfUnknownEntityIsRejected`.
- `AniListEndpointsTests` **(Q1)**: `MediaIsReturned`, `UnknownMediaIsNotFound`; run the rate limit and failure cases for both endpoints.

### Out of scope

- Covers of volumes, and removing covers nothing refers to any more (#74). Every replacement and every abandoned attempt leaves an unassigned image, as for volumes today.

### Open questions

**Q1: How does a user take a cover from AniList for an existing series?** The issue asks for this source but not for its form, and the options look different. In all of them the form opens with "Change cover" and also offers upload and removal.

| Option | For the user | Cost |
|---|---|---|
| A (recommended) | One tap on "Use cover from AniList" assigns the current cover of the linked AniList medium. No preview; the result is visible in the header at once. Works regardless of the titles stored in the app. | One small endpoint around the existing `GetMediaAsync` |
| B | An AniList search in the form; the user picks one of the covers shown. More steps, but also offers covers of other media (for example of another edition or a sequel). | No endpoint; a second search UI on the page |
| C | Upload only. Outdated or missing AniList covers have to be downloaded and uploaded by hand. | Least, but drops a part of the scope of the issue |

Recommendation: A. The series is already linked to exactly one medium, and the issue's own example (AniList cover could not be loaded on creation) is then fixed with one tap. Covers from elsewhere are what the upload is for.

### Notes

- `CreateSeriesCommand` already answers `CoverNotFound` as described in the issue; `SetVolumeCoverCommand` (volume page) is the direct model for the new command.
- The page of a volume shows its cover actions permanently. Here they are behind a button, because a permanent card would push the volumes, the main content of the page, further down.

### Revision

_N/A._

### Follow-up candidates

_None._

## #83

### Goal

A user can correct the type, titles, volume count and publication status of a series on `/series/{id}`, and delete a series that was added by mistake. The confirmation names the series and the number of editions and volumes deleted with it. After the deletion the collection overview opens, and the series can be added again from AniList.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Values can be changed; cover, editions and volumes are kept | `SeriesForm` sends the existing `UpdateSeriesCommand` | `SeriesDetailPageTests.SeriesIsEdited`; `SeriesCommandsTests`; server side: `SyncCommandApiTests.CreateAndUpdateStoreEveryValue`, `CommandsKeepAssignedCovers` (exist) |
| Deletion after a confirmation, with editions and volumes | `DeleteSeriesConfirmation` sends the existing `DeleteSeriesCommand` | `SeriesDetailPageTests.SeriesIsDeletedAfterConfirmation`; server side: `DeletingSeriesDeletesEditionsAndVolumes` (exists) |
| A deleted series can be added again from AniList | Already holds: the unique index has the filter `NOT is_deleted`, `CreateAsync` uses the query filter, `FindSeriesByAniListMediaId` ignores deleted series. No test proves it yet | `SyncCommandApiTests.DeletedSeriesCanBeAddedAgain`; `AddSeriesPageTests.DeletedSeriesCanBeAddedAgain` |
| English, formatter, warnings, tests | Whole run | Final checks of the run |
| All new UI texts in `en` and `de` | See *Localization* | `SharedResourcesTests` (extended) |

### Approach

Only the client changes. All files are in `src/Tsundoku.Client/Features/Series`.

- `SeriesInput` (pattern: `EditionInput`): `Type`, `TitleRomaji`, `TitleEnglish`, `TitleNative`, `VolumeCount` (text as entered), `PublicationStatus?`; `FromSeries(SeriesDto)`, a validity property per text field, `IsValid`, `ParseVolumeCount()`. Rules equal `SyncCommandValidator`: `TitleRomaji` is required, titles have at most `SeriesLimits.TitleLength` characters after trimming, the volume count is blank or a whole number of 0 or more. Blank is a valid value here (unknown, `null`), so its validity needs a check of its own and cannot be derived from `ParseVolumeCount() != null`.
- `SeriesCommands` (pattern: `VolumeCommands`): `Update(SeriesDto, SeriesInput)`, `Delete(SeriesDto)` and `SetCover` (#78). Texts are trimmed; a blank optional title becomes `null`.
- `SeriesForm.razor(.cs)` (pattern: `VolumeForm`): keeps the series in the version with which the form was opened, so the server recognizes a conflict; later changes of the parameter have no effect. All six values are editable, because `UpdateSeriesCommand` defines them as the editable values and replaces all of them. The volume count is a text field (`type="text" inputmode="numeric"`) for the reason given in `EditionFields.razor`. Type and publication status are `select` elements; the status has an empty option for "unknown" (pattern: filter in `SeriesListPage.razor`).
- `DeleteSeriesConfirmation.razor(.cs)` (pattern: `DeleteEditionConfirmation`): `Series`, `EditionCount`, `VolumeCount`, `IsLocked`, `OnConfirmed`, `OnCancelled`.
- `SeriesDetailEditor`: add `EditSeries` and `DeleteSeries`; opened with `OpenEditor(..., null)`.
- `SeriesDetailPage`
  - The header becomes `<section class="card">` containing `<div class="media-summary">`, as on the page of a volume. Below it the card shows the open form of the series or, if `HasActions()`, the buttons "Edit series", "Change cover" (#78) and "Delete series" in `edition__actions`. So the form replaces the buttons in place, like in `EditionSection`. `wwwroot/css/app.css` needs a rule for the space below the summary (no inline style, see the Content Security Policy).
  - Buttons that send a command get `disabled="@IsLocked"`. Commands go through `SubmitAsync`, which gives the retry of unanswered commands and the lock without further code. `GetControls` already contains the open form.
  - `LeaveAfterDeletion(commands)` as in `VolumeDetailPage`, called for `Answered` and `Unanswered`: if the commands contain a `DeleteSeriesCommand` and `Series` is `null`, navigate to `series`. For `Unanswered` this covers the case that the answer was lost but the pull shows the deletion. Otherwise the existing outcome handling applies, so an unconfirmed deletion can be repeated.
  - The projection hides the series before the server has answered. While `IsBusy`, show `LoadingIndicator` instead of the "not part of the collection" text (pattern: `VolumeDetailPage.razor`).
  - Update the summary of the class.

### Data and migrations

_None._

### Localization and configuration

No settings.

| New key | en | de |
|---|---|---|
| `SeriesDetail.EditSeries` | Edit series | Serie bearbeiten |
| `SeriesDetail.DeleteSeries` | Delete series | Serie löschen |
| `SeriesDetail.DeleteSeriesQuestion` | Delete "{0}" with all its editions ({1}) and volumes ({2})? This cannot be undone. | „{0}“ mit allen Ausgaben ({1}) und Bänden ({2}) löschen? Das kann nicht rückgängig gemacht werden. |
| `SeriesFields.Type` | Type | Typ |
| `SeriesFields.TitleRomaji` | Title | Titel |
| `SeriesFields.TitleRomajiInvalid` | Enter a title with at most {0} characters. | Gib einen Titel mit höchstens {0} Zeichen ein. |
| `SeriesFields.TitleEnglish` | English title (optional) | Englischer Titel (optional) |
| `SeriesFields.TitleNative` | Original title (optional) | Originaltitel (optional) |
| `SeriesFields.TitleTooLong` | The title must have at most {0} characters. | Der Titel darf höchstens {0} Zeichen haben. |
| `SeriesFields.VolumeCount` | Number of volumes according to AniList (optional) | Anzahl der Bände laut AniList (optional) |
| `SeriesFields.VolumeCountInvalid` | Enter a whole number of 0 or more, or leave the field empty. | Gib eine ganze Zahl ab 0 ein oder lass das Feld leer. |
| `SeriesFields.PublicationStatus` | Publication status | Veröffentlichungsstatus |
| `SeriesFields.PublicationStatusUnknown` | Unknown | Unbekannt |
| `PublicationStatus.Releasing` | Being published | Erscheint |
| `PublicationStatus.Finished` | Completed | Abgeschlossen |
| `PublicationStatus.NotYetReleased` | Not yet published | Noch nicht erschienen |
| `PublicationStatus.Cancelled` | Cancelled | Abgebrochen |
| `PublicationStatus.Hiatus` | On hiatus | Pausiert |

Type names reuse `SeriesType.*`.

### Concept and documentation

- `docs/concept.md` 10, `/series/{id}`: edits type, titles, volume count and publication status; deletes the series with all its editions and volumes after a confirmation and then opens the collection overview.
- `docs/architecture.md`: no change needed for this issue.

### Tests

`tests/Tsundoku.Client.Tests`

- `Features/Series/SeriesCommandsTests` (new, pattern: `EditionCommandsTests`): `UpdateTakesOverEveryValue` (also trimming and blank → `null`), `DeleteRefersToSeries`, `UnchangedInputKeepsValues` (all values set; optional values missing).
- `Features/Series/SeriesInputTests` (new): blank and too long titles; volume count blank, `0`, `12`, `-1`, `1.5`, text, larger than `int`.
- `Features/Series/SeriesDetailPageTests`
  - `SeriesIsEdited`: a series with cover, edition and volume; the form shows the stored values; the command carries all new values and the version shown; the header shows the new titles; cover, edition and volume are still there; the form closes.
  - `SeriesEditIsBasedOnVersionShown`: a change received while the form is open does not alter the base version or the entered values.
  - `InvalidSeriesIsNotSent` (theory over the fields).
  - `SeriesIsDeletedAfterConfirmation`: exact question with both numbers for two editions; cancel sends nothing; confirming sends one `DeleteSeriesCommand` and opens `series`.
  - `RunningDeletionShowsLoadingIndicator`; `UnansweredDeletionOpensCollection`; `UnansweredDeletionOfStoredSeriesIsRepeated` (same `CommandId`, then `series` opens); `UnansweredSeriesEditIsRepeated` (same `CommandId`).
  - `DoubleTapDoesNotDeleteSeries`; `DoubleTapOnEditSeriesDoesNotSave`.
  - `FormOfSeriesHidesOtherActions`: while a form of the series is open, the actions of the page and its editions are not offered.
  - Existing tests must stay as they are; `HeaderShowsSeries` selects `.media-summary` and stays valid with the new header.
- `Features/Series/AddSeriesPageTests.DeletedSeriesCanBeAddedAgain`: the store contains a deleted series with the same AniList ID; selecting the search result shows the edition form and sends a `CreateSeriesCommand` with a new ID.
- `Localization/SharedResourcesTests.EveryPublicationStatusHasText` (pattern: `EverySeriesTypeHasText`).

`tests/Tsundoku.Server.Tests`

- `SyncCommandApiTests.DeletedSeriesCanBeAddedAgain` (integration): create, delete and create a series with the same AniList ID and a new entity ID; the second creation is applied, and the feed contains the tombstone and the new series.

### Out of scope

- The cover in this form (#78 has its own command and form), restoring a deleted series, changing the linked AniList medium (`AniListMediaId` cannot be changed after the creation).

### Open questions

_None._

### Notes

- Volume count and publication status are editable but, as today, shown nowhere outside the form. Concept 10 lists only cover, titles, type and AniList link for the header, so the plan does not add them.
- No background job of the concept overwrites the values of a series, so a correction by the user lasts.

### Revision

_N/A._

### Follow-up candidates

- Show the volume count and the publication status of a series in the header of `/series/{id}` (`SeriesDetailPage.razor`). Both are stored when the series is created and become editable with #83, but no page displays them.

## Whole run

- No code, test or documentation was changed, and no build or test was run by the planner. All statements come from reading the code at the commit above.
- Docker is not available (`docker info` fails), so the integration tests named above (`SyncCommandApiTests`) only run in CI. The implementer runs with `--filter "Category!=Integration"`. The end-to-end rejection and assignment on the server are therefore first proven in CI.
- Both issues change `SeriesDetailPage`, `SeriesDetailEditor`, `GetControls` and `ShowOutcome`; `SeriesCommands` is shared.
