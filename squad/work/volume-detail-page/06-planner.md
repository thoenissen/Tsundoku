Role: planner
Commit: 95d45a2
Verdict: plan ready

## Goal

`/volumes/{id}` is a placeholder today. Afterwards a tap on a volume tile opens a page that shows all values of the volume with its cover, status, series and edition. The user can edit number, label, ISBN, release date and list price, set any status, upload, replace or remove the cover, and delete the volume after a confirmation. A chosen cover is saved immediately, independent of the form for the other values, even if the user leaves the page or opens another volume while the image is still uploading. An ISBN with a wrong check digit is reported at the field and is also rejected by the server.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Invalid ISBNs are rejected | `Isbn13.IsValid` (length, prefix, checksum) in `Tsundoku.Shared`, used by `SyncCommandValidator` (client and server) and by the form | `Isbn13Tests`; `SyncCommandValidatorTests.MalformedIsbnIsInvalid` (extended); `VolumeInputTests`; `VolumeDetailPageTests.InvalidInputIsNotSent`; `SyncCommandApiTests.InvalidCommandIsRejected` (extended) |
| Changes are applied via commands | `UpdateVolumeCommand`, `SetVolumeStatusCommand`, `DeleteVolumeCommand` (exist) and `SetVolumeCoverCommand` (new), all through `CommandDispatcher` | `VolumeDetailPageTests` asserts the sent commands per action; `DataAccessConventionTests` (unchanged) keeps components off `HttpClient`, `SyncClient` and `SyncService` |
| Cover upload, saved as soon as the file is chosen; removal of the cover (maintainer answers); unknown cover ID is `Rejected` (maintainer comment) | `CoverClient` stores the image, then `SetVolumeCoverCommand`; the handler checks that the image exists | `VolumeDetailPageTests.UploadedCoverIsAssigned`, `CoverChosenBeforeLeavingIsAssigned`, `CoverChosenBeforeOpeningOtherVolumeIsAssigned`, `CancelledFileChooserChangesNothing`, `CoverIsRemoved`; `SyncCommandApiTests.UnknownCoverOfVolumeIsRejected`, `VolumeCoverIsAssignedReplacedAndRemoved` |
| Status change | Status buttons on the page | `VolumeDetailPageTests.StatusIsChanged` |
| Soft delete with confirmation | `DeleteVolumeConfirmation`, existing `DeleteVolumeCommand` (the interceptor makes it a soft delete) | `VolumeDetailPageTests.VolumeIsDeletedAfterConfirmation` |
| English code, comments, documentation | All new files | Review |
| Formatter, warnings, tests | `reihitsu-format --force` over the changed paths, `dotnet build -c Release`, tests | CI |
| New UI texts in `en` and `de` | Keys below in both `.resx` files | `SharedResourcesTests` (existing parity test) |

## Approach

### Shared (`src/Tsundoku.Shared`)

- **`Features/Volumes/Isbn13.cs`** (new, static): `bool IsValid(string isbn)`: exactly 13 ASCII digits, prefix `978` or `979`, weighted sum (1, 3, 1, ...) divisible by 10. `SyncCommandValidator.IsIsbnValid` keeps `null` as valid and otherwise calls it, so client and server apply one rule. Later scan work can reuse it.
- **`Features/Volumes/SetVolumeCoverCommand.cs`** (new): `sealed record SetVolumeCoverCommand : SyncCommand` with `public required Guid? CoverImageId { get; init; }`; `null` removes the cover. `required` makes a request without the property malformed instead of silently clearing the cover.
  - Decision: a separate command instead of a property on `VolumeDataCommand`. `UpdateVolumeCommand` replaces every value it carries, so every sender that omits the cover would clear it, and two existing tests require that an update keeps it (`CommandProjectionTests.ChangesKeepCover`, `SyncCommandApiTests.CommandsKeepAssignedCovers`). #78 states the same reasoning for series. A refused cover also cannot take the text changes with it (#75).
  - Register it on `SyncCommand` as `"SetVolumeCover"`; rule in `SyncCommandValidator`: `CoverImageId != Guid.Empty`.
- **`Features/Covers/CoverLimits.cs`** (new): `MaxImageSize = 5 * 1024 * 1024`. `CoverExtensions.MaxImageSize` on the server becomes `= CoverLimits.MaxImageSize`, so its users stay unchanged and the client knows the limit.

### Server (`src/Tsundoku.Server`)

- **`VolumeCommandHandler.SetCoverAsync`**: volume missing or deleted → `Unavailable(volume)`; `CoverImageId != null` and no such row in `_context.CoverImages` (`AnyAsync`; the query filter excludes deleted images) → `Rejected(CoverNotFound)`; otherwise assign and return `Changed(command, volume)`. Same check as `SeriesCommandHandler.CreateAsync`. The executor already holds the change-sequence lock, so the check is free of races.
- **`SyncCommandExecutor.HandleAsync`**: one more case.

### Client: shared page behavior (`src/Tsundoku.Client/Features/Sync`)

The new page needs exactly what `SeriesDetailPage` has: sending one change at a time, keeping unanswered commands for an unchanged retry, ignoring outcomes of an entity no longer shown, and locking buttons for one second after controls were replaced (concept section 10).

- **`CollectionPage.cs`** (new): `abstract class CollectionPage : ComponentBase, IDisposable`, extracted from `SeriesDetailPage.razor.cs`. It takes over:
  - the injected `Store`, `Dispatcher`, `TimeProvider`, `Navigation`, the subscription to `Store.Changed`, and `Reload`;
  - `_visit`, `_unconfirmedCommands`, `_isBusy`, `CanSubmit`, `SubmitAsync`, `RetryAsync`, `DispatchAsync`, and a method that resets them and starts a new visit when another ID is shown. Disposing also ends the visit;
  - the lock (`_lockDuration`, `_closed`, `_renderedControls`, `_lock`, `IsLocked`, `OnAfterRenderAsync`, `Dispose`).
  - Each page keeps its own problem enum and texts and implements two members, in shape:

    ```csharp
    protected abstract object GetControls();
    protected abstract void ShowOutcome(SubmissionOutcome outcome, IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult> results);
    ```

    `SubmissionOutcome` (new enum): `Started` (clear the problem), `Invalid` (the validator refused, nothing was sent), `Unanswered`, `Answered`.
  - **The end of a visit only suppresses what touches the page** (outcome, problem, busy state, editor, navigation). It never stops a command from being sent, neither for a plain change (as today) nor for one that is still being prepared.
  - A second protected method sends commands that need a preparation, here the cover upload:

    ```csharp
    protected Task PrepareAndSubmitAsync(Func<Task<IReadOnlyList<SyncCommand>?>> prepare, Action showFailure);
    ```

    - It requires `CanSubmit` but not an open lock: choosing a file is no double tap, and ignoring the choice silently would look like an error.
    - It captures the visit **once, before the preparation**, then sets the busy state and reports `Started`. When `prepare` returns commands, it validates and dispatches them **whether or not the visit has ended**. When it returns `null`, nothing is sent and `showFailure` is called, but only in the captured visit.
    - The captured visit also decides about everything after the preparation. The part that sends must therefore take the visit as an argument instead of reading `_visit` again, and must not set the busy state or report `Started` once more. Otherwise it would lock the volume shown by then and show the outcome of the other one there.
    - `prepare` reads and writes no state of the page; everything it needs is captured when the user acts. Its failure reaches the page only through `showFailure`.
- **`SeriesDetailPage`** inherits from it (`@inherits CollectionPage`) without any visible change. **`SeriesDetailPageTests` must pass unmodified**; that is the proof of the refactoring. Do this step first and commit it separately.
- Decision: extract instead of copy, because about 150 lines with subtle timing would otherwise exist twice.
- **`CommandProjection`**: case for `SetVolumeCoverCommand` through `Change(state.Volumes, ...)`. Like on series creation, the client cannot check whether the image is stored; a rejection undoes the change.

### Client: cover upload (`src/Tsundoku.Client/Features/Covers`, new folder)

- **`CoverClient.cs`**: `Task<CoverUploadStatus> UploadAsync(Guid id, IBrowserFile file)`, registered in `Program.cs` and `ClientTestContext`. Pages may inject it for the reason given on `AniListSearchClient`: storing an image does not change the collection.
  - `file.Size` above `CoverLimits.MaxImageSize`, or a content type that `MediaTypeHeaderValue.TryParse` refuses (browsers report an empty one for unknown files) → `Refused` without a request.
  - Reads the whole file into memory with `OpenReadStream(CoverLimits.MaxImageSize)`; `IOException` or `JSException` → `Refused`. Opening the stream is the first thing the method does after the checks, with nothing awaited before it, because the browser finds the file through the input element, which is gone once the user has left the page. Uploading from memory does not need the element any more.
  - `PUT api/covers/{id}` with the content type of the file. `201`/`204` → `Stored`; `409`/`413`/`415` → `Refused`; everything else, `HttpRequestException` and `OperationCanceledException` → `Failed`.
- **`CoverUploadStatus.cs`**: `Stored`, `Refused`, `Failed`.

### Client: the page (`src/Tsundoku.Client/Features/Volumes`)

- **`VolumeText.cs`** (new, static): number format and "label or number" from `VolumeTile.Text`, used by `VolumeTile`, the page and the form. `VolumeTileTests` stay unchanged.
- **`VolumeStatusButtons.razor(.cs)`** (new): the four buttons extracted from `VolumeSelectionBar`, with `Selected` (`VolumeStatus?`, sets `aria-pressed`; no attribute while `null`), `IsDisabled`, `OnStatusSelected`. `VolumeSelectionBar` uses it with `Selected` unset.
- **`VolumeInput.cs`** (new), following `EditionInput`: `Number`, `Label`, `Isbn`, `ListPrice` as entered texts, `ReleaseDate` as `DateOnly?`; `Is...Valid` per field, `IsValid`, `FromVolume(VolumeDto, CultureInfo)`, `Parse...`.
  - Decimals: `,` and `.` both count as decimal separator in every language, group separators are not accepted (replace `,` by `.`, then parse invariant with `AllowDecimalPoint` and surrounding whitespace only). `NumberStyles.Number` with the German culture would read `2.5` as 25. No sign is allowed, so negative values are invalid.
  - List price: blank or 0 to `VolumeLimits.MaxListPrice`, at most two entered decimals (`decimal.Scale`), so `1.000` is reported instead of stored as 1.
  - ISBN: whitespace and hyphens are removed, blank becomes `null`, then `Isbn13.IsValid`. Label: trimmed, blank becomes `null`, at most `VolumeLimits.LabelLength`.
- **`VolumeCommands.cs`** (new, static), following `EditionCommands`: `Update(VolumeDto, VolumeInput)`, `SetStatus`, `SetCover`, `Delete`, each with the version of the passed volume as `BaseVersion`.
- **`VolumeForm.razor(.cs)`** (new), following `EditionForm`: captures the volume when it opens, so the update is based on the values the user saw; reports errors at the fields; raises `OnSubmitted` and `OnCancelled`. Number, ISBN and price are `type="text"` (`inputmode` `decimal` or `numeric`), for the reason in the comment of `EditionFields.razor`. The date is `type="date"`; the form has no `novalidate`, so the browser refuses to submit a half-entered date.
- **`DeleteVolumeConfirmation.razor(.cs)`** (new), following `DeleteEditionConfirmation`.
- **`VolumeDetailEditor.cs`** (`None`, `Edit`, `Delete`) and **`VolumeDetailProblem.cs`** (`None`, `NotSaved`, `Unconfirmed`, `DuplicateIsbn`, `CoverRefused`, `CoverNotUploaded`), new enums.
- **`VolumeDetailPage.razor(.cs)`**: replaces the placeholder and inherits from `CollectionPage`.
  - Loading, failed load and unknown volume look like on `SeriesDetailPage`, with the heading `Pages.Volume` (`PageTests` stays valid). `Volume == null` while a request of the page is running shows the loading indicator, because a pending deletion hides the volume at once.
  - Heading: the label, or "Volume {number}". Below: cover (larger than in lists, empty box without one), link to `series/{seriesId}` with the series title, edition name, status with icon, date of receipt. Then number, label, ISBN, release date and list price; a missing value shows "–". Dates and price use `CultureFormatting`; `ReceivedAt` is converted with `TimeProvider.LocalTimeZone` first.
  - Status section with `VolumeStatusButtons`; every tap sends a command, also for the current status (same reason as the comment in `SeriesDetailPage.SetStatusAsync`).
  - Cover section: `InputFile` with a label and `accept="image/jpeg,image/png,image/webp"`, and a button "Remove cover" if there is one. Choosing a file saves it at once, without a preview or a further button: the page captures the volume shown, creates a new UUID v7, and calls `PrepareAndSubmitAsync`. The preparation uploads the image and returns `SetVolumeCoverCommand` for the captured volume with its ID and version, never for `Id` or `Volume` at the time the upload ends. Cancelling the file chooser also raises `OnChange`, with an empty list, and reading `File` then throws. The handler therefore first checks `FileCount` and returns if it is 0, before it reads `File` or calls `PrepareAndSubmitAsync`: no request, no busy state, and a shown problem stays. "Remove cover" sends the command with `null` through the regular `SubmitAsync` (so the lock applies), without a confirmation, because the image can be uploaded again. `Refused` and `Failed` send no command and show `CoverRefused` or `CoverNotUploaded` through `showFailure`.
  - Buttons "Edit volume" and "Delete volume". While the form or the confirmation is open, the status, cover and action buttons are not offered, like `HasActions` on the series page; otherwise a status change would turn the open form into a conflict with itself.
  - `GetControls`: ID, loaded, load failed, volume present, open editor, whether there is a cover, problem.
  - Outcomes: `Invalid` → `NotSaved`. `Unanswered` → `Unconfirmed` with "Try again"; the editor stays. `Answered` with `DuplicateIsbn` → the form stays open with its input and the problem is shown. Any other rejection → close the editor, `NotSaved` (a volume deleted by another user is gone after the pull and shows the "not part of the collection" notice). Success → close the editor.
  - After a deletion, answered or not, and only in the same visit: if `Store.FindVolume(Id)` is `null`, open `series/{seriesId}` (captured before sending); otherwise show the problem.
- **`wwwroot/css/app.css`**: larger cover, list of values, pressed status button (colors like `.volume-tile[aria-pressed="true"]`). The rules of `.selection-bar__statuses` move to a class of `VolumeStatusButtons`. No inline styles (CSP).

## Data and migrations

_None._ `Volume.CoverImageId` with its foreign key and the unique ISBN index exist.

## Localization and configuration

No settings. Reused keys: `Pages.Volume`, `VolumeStatus.*`, `Common.*`, `Collection.LoadFailed`, `SeriesDetail.SetStatus`, `SeriesDetail.BackToCollection`, `SeriesDetail.NotSaved`, `SeriesDetail.Unconfirmed` (their texts fit unchanged).

New keys in `SharedResources.resx` and `SharedResources.de.resx`:

| Key | en | de |
|---|---|---|
| `VolumeDetail.Title` | Volume {0} | Band {0} |
| `VolumeDetail.NotFound` | This volume is not part of the collection. | Dieser Band ist nicht Teil der Sammlung. |
| `VolumeDetail.ReceivedOn` | Received on {0} | Erhalten am {0} |
| `VolumeDetail.Edit` | Edit volume | Band bearbeiten |
| `VolumeDetail.Delete` | Delete volume | Band löschen |
| `VolumeDetail.DeleteQuestion` | Delete "{0}"? This cannot be undone. | „{0}“ löschen? Das kann nicht rückgängig gemacht werden. |
| `VolumeDetail.DuplicateIsbn` | Another volume already has this ISBN. | Ein anderer Band hat bereits diese ISBN. |
| `VolumeDetail.Cover` | Cover | Cover |
| `VolumeDetail.UploadCover` | Upload cover | Cover hochladen |
| `VolumeDetail.ReplaceCover` | Replace cover | Cover ersetzen |
| `VolumeDetail.RemoveCover` | Remove cover | Cover entfernen |
| `VolumeDetail.CoverHint` | JPEG, PNG or WebP, at most {0} MB. | JPEG, PNG oder WebP, höchstens {0} MB. |
| `VolumeDetail.CoverRefused` | This file cannot be used as cover. Choose a JPEG, PNG or WebP image of at most {0} MB. | Diese Datei kann nicht als Cover verwendet werden. Wähle ein JPEG-, PNG- oder WebP-Bild mit höchstens {0} MB. |
| `VolumeDetail.CoverNotUploaded` | The cover could not be uploaded. Please choose the image again. | Das Cover konnte nicht hochgeladen werden. Bitte wähle das Bild erneut aus. |
| `VolumeFields.Number` | Number | Nummer |
| `VolumeFields.NumberInvalid` | Enter a number of 0 or more, for example 3 or 2.5. | Gib eine Zahl ab 0 ein, zum Beispiel 3 oder 2,5. |
| `VolumeFields.Label` | Label | Bezeichnung |
| `VolumeFields.LabelHint` | Shown instead of the number. | Wird anstelle der Nummer angezeigt. |
| `VolumeFields.LabelInvalid` | Enter a label with at most {0} characters. | Gib eine Bezeichnung mit höchstens {0} Zeichen ein. |
| `VolumeFields.Isbn` | ISBN | ISBN |
| `VolumeFields.IsbnInvalid` | Enter a valid ISBN with 13 digits. Check it for typing errors. | Gib eine gültige ISBN mit 13 Ziffern ein. Prüfe sie auf Tippfehler. |
| `VolumeFields.ReleaseDate` | Release date | Erscheinungsdatum |
| `VolumeFields.ListPrice` | List price (€) | Listenpreis (€) |
| `VolumeFields.ListPriceInvalid` | Enter an amount with at most two decimals, for example 7.50. | Gib einen Betrag mit höchstens zwei Nachkommastellen ein, zum Beispiel 7,50. |

## Concept and documentation

- `docs/concept.md` 6.2: `Isbn` additionally has the prefix 978 or 979 and a valid check digit; a volume cover is assigned, replaced or removed by its own command, so changing the other values keeps it.
- `docs/concept.md` 9: name `SetVolumeCover` in the list of example commands.
- `docs/concept.md` 10, row `/volumes/{id}`: what the page shows and edits, that a chosen cover is saved immediately (also if the user leaves the page during the upload) and can be replaced and removed, the deletion after a confirmation that opens the series, and that the button lock also applies here. ISBN via scan, order history and read state stay named as they are.
- `docs/architecture.md`, "Client data layer": the retry and lock behavior now lives in `CollectionPage`, used by `SeriesDetailPage` and `VolumeDetailPage`; leaving a page suppresses the outcome of a change, never the change itself. "Covers", "Upload": `CoverClient` uploads and `SetVolumeCoverCommand` assigns.

## Tests

`tests/Tsundoku.Client.Tests`

- `Infrastructure` (change, needed by the cover tests; existing tests stay unchanged):
  - `RecordedRequest` gets `IReadOnlyList<byte>? Content` and `string? ContentType`, filled by `StubHttpMessageHandler.SendAsync` from `request.Content`. `Body` stays as it is; as decoded text it is lossy for image bytes, and `Headers` does not contain content headers.
  - `StubHttpMessageHandler.RespondToPrefixAsync(HttpMethod, string, Func<HttpRequestMessage, Task<HttpResponseMessage>>)`: a delayed answer for a path whose end the page generates. `_prefixResponses` holds this asynchronous form, and `RespondToPrefix` wraps its function, as `Respond` and `RespondAsync` already do for exact paths.
  - bUnit's `UploadFiles` blocks until the handler of the page has finished (tried with bUnit 2.15.2 in a scratch project). A test with a delayed answer therefore runs it in `Task.Run`, waits for the recorded `PUT` with `WaitForAssertion`, and awaits the task after it has completed the answer. In the same trial the component could be disposed meanwhile and the handler ran to its end.

- `Features/Volumes/Isbn13Tests` (new): valid `9783551790019`, `9791234567896`; invalid: wrong check digit `9783551790018`, two swapped digits, valid EAN without ISBN prefix `4006381333931`, wrong length, letters, non-ASCII digits, hyphens.
- `Features/Volumes/VolumeInputTests` (new): `2,5` and `2.5` both give 2.5 with `de` and `en`; blank, negative, text and `1.234,50` are invalid; price limits, three decimals invalid, blank gives `null`; ISBN with hyphens and spaces is normalized; blank texts give `null`; `FromVolume` followed by parsing returns the values of the volume in both cultures.
- `Features/Volumes/VolumeDetailPageTests` (new, modelled on `SeriesDetailPageTests` with `CollectionServerStub` and `FakeTimeProvider`):
  - `PageShowsVolume`: heading, link to the series, edition, cover source, values, status; `MissingValuesAreMarked`. Compare dates and prices with the output of `CultureFormatting` for the current culture.
  - `DateOfReceiptIsShownInLocalTime`: `FakeTimeProvider.SetLocalTimeZone` with a custom zone of UTC+2 and `ReceivedAt` 2026-03-14T23:30Z; the page shows the literal date 2026-03-15 formatted with `CultureFormatting`, not 2026-03-14. The default zone of `FakeTimeProvider` is UTC, which would not notice a missing conversion, and a zone that differs from the one of the machine also catches `ToLocalTime()`.
  - `PageWaitsForCollection`, `LoadFailureOffersReload`, `UnknownVolumeIsReported` (unknown and deleted).
  - `VolumeIsEdited`: one `UpdateVolumeCommand` with every value and the version shown; `EditIsBasedOnVersionShown`: a pull while the form is open does not change `BaseVersion`.
  - `InvalidInputIsNotSent` (theory: number, label, ISBN, price): message at the field, no request.
  - `DuplicateIsbnKeepsInput`: the server rejects, the message appears, the form still holds the input, and a corrected ISBN is saved.
  - `StatusIsChanged`: `SetVolumeStatusCommand`, `aria-pressed`, date of receipt appears.
  - `UploadedCoverIsAssigned`: one `PUT` whose `Content` equals the chosen bytes (including some that are not valid UTF-8, such as `0xFF 0xD8 0x80`) and whose `ContentType` is that of the file, recorded before the command; the command carries the ID from the path; the image is shown. `ReplacedCoverHasNewIdentifier`. `CoverIsRemoved`: command with `null`.
  - `CancelledFileChooserChangesNothing`: first a refused upload (`413`) shows its problem; then the test raises `OnChange` of the `InputFile` through `InvokeAsync` with `new InputFileChangeEventArgs([])`. No exception, no further `PUT` and no command, the problem is still shown, the markup is unchanged and the controls are enabled. An image chosen afterwards is uploaded and assigned.
  - `CoverChosenBeforeLeavingIsAssigned`: the upload is pending, `DisposeComponentsAsync`, then the server answers `201`. Exactly one `SetVolumeCoverCommand` follows, with the ID and the shown version of the volume and the cover ID of the `PUT`; the `CollectionStore` shows the cover on the volume; no navigation.
  - `CoverChosenBeforeOpeningOtherVolumeIsAssigned`: the upload is pending, the page shows another volume, its form is opened and changed, then the upload ends. Exactly one command is sent, for the first volume. While that command is unanswered (`RespondAsync`) and after its answer, the page still shows the other volume with the open form and its input, without a problem and with enabled controls.
  - `FailedCoverForOtherVolumeIsIgnored` (theory: upload answered with `413`, with `500`, and stored but the command unanswered): the other volume shown by then has no problem and keeps its open form and enabled controls; a failed upload sends no command.
  - `RefusedCoverIsNotAssigned` (theory: too large without a request, empty content type without a request, `413`, `415`) and `FailedUploadIsReported` (`500`, no connection): message, no command.
  - `VolumeIsDeletedAfterConfirmation`: nothing is sent before the confirmation; then one `DeleteVolumeCommand`, and `series/{id}` opens. `DeletionCanBeCancelled`.
  - `UnansweredChangeIsRepeated`: the same `CommandId` is sent again; `UnansweredDeletionOpensSeries` when the pull shows the volume as deleted.
  - `DoubleTapThatOpensPageDoesNotChangeStatus`, `DoubleTapDoesNotDeleteVolume`; `OtherVolumeResetsPage`; `OutcomeForOtherVolumeIsIgnored` (including no navigation after a late answer to a deletion).
- `Features/Covers/CoverClientTests` (new): mapping of the status codes, missing connection, timeout.
- `Features/Sync/SyncTestData.CreateCommandsOfEveryType`: add `SetVolumeCoverCommand`; the existing completeness tests for serialization, validation and projection then cover it.
- `Features/Sync/SyncCommandSerializationTests`: a `SetVolumeCover` command without `coverImageId` is refused, with `null` it is read.
- `Features/Sync/SyncCommandValidatorTests`: `MalformedIsbnIsInvalid` gets the wrong check digit and the wrong prefix; `EmptyIdentifiersAreInvalid` gets `CoverImageId = Guid.Empty`; `null` is valid.
- `Features/Sync/CommandProjectionTests`: the cover is set, replaced and removed, raises the version once, and leaves the other values; the same cover again has no effect. `ChangesKeepCover` stays unchanged.
- `Features/Series/SeriesDetailPageTests`: unchanged and passing.

`tests/Tsundoku.Server.Tests` (integration, run in CI only)

- `SyncCommandFactory.SetCover(volumeId, baseVersion, coverImageId)`; `SyncCommandApiTests.EveryCommandTypeIsHandled` gets the new command with an uploaded cover (the versions of the following volume commands shift by one).
- `SyncCommandApiTests.VolumeCoverIsAssignedReplacedAndRemoved`: through upload and commands, read from the change feed.
- `SyncCommandApiTests.UnknownCoverOfVolumeIsRejected`: unknown and deleted ID give `Rejected` with `CoverNotFound`, the request ends with `200`, a following command is applied, the volume keeps its cover. This is the reproduction of the case in the maintainer comment; write it before the check in the handler.
- `SyncCommandApiTests.InvalidCommandIsRejected`: a volume whose ISBN has a wrong check digit is `Invalid`.
- `ChangeOfDeletedEntityIsRejectedAndLogged` and `ChangeOfUnknownEntityIsRejected`: add the new command.

## Out of scope

- Order history, read state, ISBN via scan (named by the issue), and the derived "pre-ordered" display (#27).
- Cover of a series (#78), clean-up of replaced covers (#74), covers in the offline outbox (#39, #75).
- Editing `ReceivedAt`: it is derived from the status (concept 7.1) and not in the issue; the page only shows it.
- `CreateVolumeCommand` with a cover: nothing in the app would send it.
- Reporting the outcome of a change after the user has left the page: see `Notes`.

## Open questions

_None._ The maintainer has answered both earlier questions (see `Revision`).

## Notes

- `gh api` shows #21 as closed; the dependency is met. All commands except the cover command exist on the server and in the projection, so this run adds the page around them.
- Today the validator only checks for 13 digits. The new rule also requires 978/979: only these are ISBNs, and the concept (8.4) and #34 use the same rule. All ISBNs in the existing tests pass it. No page could enter an ISBN so far; one stored through the API with a wrong check digit would stay and be reported at the next edit.
- ISBN-10 is not accepted or converted; the form asks for 13 digits.
- "Ordered" can be set by hand without an order, as on the series page.
- After the user has left the page or opened another volume, an upload that fails, a rejected command and a missing answer are not reported, and nothing is repeated. This is how every change behaves today (`OutcomeForOtherSeriesIsIgnored`). Closing or reloading the app ends a running upload like any other request; surviving that is the job of the outbox (#39).
- A user who leaves the volume during an upload, comes back and chooses another cover or removes it sends two commands for one volume. The last one to arrive wins (concept section 9), which is the earlier choice if its upload ends later. The plan accepts this rare case, because the page then shows the cover that was stored and the user can choose again. Within one visit this cannot happen, because the controls are disabled during the upload.
- How a browser and the script of `InputFile` behave is covered by no test, because bUnit replaces them. The plan reviewer read in `blazor.webassembly.js` that the input element is only needed to open the stream, that a cancelled file chooser raises `OnChange` with an empty list, and that the same file can be chosen again after a failed upload (`05-plan-reviewer.md`). Worth one manual try each of leaving the page during an upload and of cancelling the file chooser.
- Checked by reading, not by running, apart from the trial of `UploadFiles` under `Tests`: the code was not built. Docker is not available in this session, so the integration tests only run in CI.

## Revision

Revision 2 of the plan; replaces `04-planner.md`. Findings of `05-plan-reviewer.md`:

| Finding | Addressed by |
|---|---|
| 4 (blocking): cancelling the file chooser raises `OnChange` without a file and would end in an unexpected error | The handler of the cover section returns on an empty selection before anything else; test `CancelledFileChooserChangesNothing` |
| 5 (note): a failed upload is not reported after the user has left the page | No change, as decided in `00-lead.md`; it stays under `Notes` and `Out of scope` |

Findings of `03-plan-reviewer.md`, closed by `05-plan-reviewer.md` and still addressed the same way:

| Finding | Addressed by |
|---|---|
| 1 (blocking): a cover chosen before leaving the page is uploaded but never assigned | `CollectionPage.PrepareAndSubmitAsync`; tests `CoverChosenBeforeLeavingIsAssigned`, `CoverChosenBeforeOpeningOtherVolumeIsAssigned`, `FailedCoverForOtherVolumeIsIgnored` |
| 2 (note): the test infrastructure cannot observe image bytes, content type or a delayed upload | `RecordedRequest.Content` and `ContentType`, `StubHttpMessageHandler.RespondToPrefixAsync` |
| 3 (note): the conversion of `ReceivedAt` is not proved | Test `DateOfReceiptIsShownInLocalTime` |

Answers of the maintainer from `00-lead.md`:

| Answer | Addressed by |
|---|---|
| The cover of a volume can be removed | `SetVolumeCoverCommand` accepts `null`; button "Remove cover" on the page (key `VolumeDetail.RemoveCover`); tests `CoverIsRemoved` and `VolumeCoverIsAssignedReplacedAndRemoved`; concept sections 6.2 and 10 |
| A chosen cover is saved immediately after the file is chosen | Own cover section outside `VolumeForm`; choosing the file uploads and assigns it in one step, also when the user leaves the page meanwhile; tests `UploadedCoverIsAssigned` and the ones of finding 1; concept section 10 |

Everything else is unchanged from `04-planner.md`.

## Follow-up candidates

- **Scale down large cover photos in the browser.** Photos of current phones can exceed the limit of 5 MB (concept 6.2, `CoverLimits.MaxImageSize`), so photographing a cover ends with "This file cannot be used as cover". Blazor's `IBrowserFile.RequestImageFileAsync` can scale an image before the upload; it only works with real browser files, so it needs a seam for bUnit tests. No open issue covers this.
