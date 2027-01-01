Role: planner
Commit: 35b250f220374f5fefaa962af1458ed37dffafd4
Verdict: #125: open questions; #126: plan ready

The approach of #125 assumes the recommended answer to its open question. Only the parts marked *(Q1)* depend on it.

## #125

### Goal
Assigning a scanned ISBN to an existing volume also fills the gaps of this volume: it gets the looked-up cover if it has none, and the looked-up release date if it has none and the source knows the day. The form says beforehand what the volume gets. A cover or a release date the volume already has is never touched, and a cover that cannot be stored never stops the assignment.

### Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| An existing volume without a cover can get the cover of the lookup | `VolumeAssigner.AssignAsync` stores the cover, `SendAsync` sends `SetVolumeCover` after the ISBN was assigned | `ScanPageAssignmentTests.GapsOfVolumeAreFilled`, `IsbnAssignmentApiTests.GapsOfVolumeAreFilled` |
| An existing volume without a release date can get the one of the lookup | `VolumeCommands.AssignIsbn` with the new parameter `releaseDate` | the same two |
| Existing covers and release dates do not change | `AssignIsbn` uses `volume.ReleaseDate ?? releaseDate`; `SetVolumeCover` is only sent if the store shows no cover; both are decided on the state after the cover was stored | `ProposedVolumeIsAssignedAndReceived` (volume with both values), `ValuesAddedMeanwhileAreKept`, `VolumeCommandsTests.AssigningIsbnKeepsOtherValues` |
| The ISBN is assigned even if the cover cannot be stored | A failed `StoreCoverAsync` only omits `SetVolumeCover`; the result says so | `FailedCoverStillAssignsIsbn` |
| English; format, warnings, tests | Whole run | Whole run |
| New UI texts in `en` and `de` | Three new keys, one changed text | `SharedResourcesTests` (existing) |

### Approach
All code is in `src/Tsundoku.Client/Features`. The server, the sync protocol and `CommandProjection` do not change: `UpdateVolume` already carries `ReleaseDate`, and `SetVolumeCover` exists.

**`Scan/IsbnAssignment.razor(.cs)`**

- Two private properties decide what is offered, for the selected existing volume only:
  - `OffersCover`: the volume has no `CoverImageId`, the lookup has a `CoverImageUrl`, and `_isCoverHidden` is `false`. A cover the browser could not load is not on the screen, so it is neither announced nor taken over.
  - `OfferedReleaseDate` (`DateOnly?`): the volume has no `ReleaseDate` and the source knows the day. Year or month alone are not taken over, as for a created volume: concept 8.2 forbids inventing a day. Make `VolumeAssigner.GetFullDate` public and use it here instead of a second copy.
- *(Q1)* Below the selection of the volume, next to the existing hint `NumberHasOtherIsbn`, one `<p class="isbn-assignment__hint">` tells what the volume also gets: cover, release date, or both. Nothing is shown if nothing is offered or a new volume is selected.
- `SubmitAsync` passes both offers on: `Assigner.AssignAsync(Isbn, volume, OffersCover, OfferedReleaseDate)`. The hint and the assignment use the same properties, so they cannot differ.
- `GetLayout()` has to include whether a cover and a release date are offered. The hint moves the submit button, and the page locks its buttons for a moment only if this state changes. So far, choosing another existing volume did not change the layout.

**`Scan/VolumeAssigner.cs`, `Scan/UnresolvedScanAssignment.cs`, `Scan/UnresolvedScanQueue.cs`**

`UnresolvedScanAssignment` gets `Guid? CoverImageId { get; set; }`: the stored cover that is assigned after the ISBN, `null` if there is none. `BeginAssignment` stays as it is; its `isCoverExpected` is now `takesCover` for an existing volume.

Order in `AssignAsync(string isbn, VolumeDto volume, bool takesCover, DateOnly? releaseDate)`:

1. `BeginAssignment`, `WaitUntilSentAsync` (unchanged).
2. If `takesCover`: `StoreCoverAsync` under a new UUID v7; keep the ID in `assignment.CoverImageId` only if it was stored.
3. Read the volume again: `_store.FindVolume(volume.Id) ?? volume`. Storing can take many seconds, in which the volume can have been edited here or changed by a pull. Create `AssignIsbn` from these current values, but keep the `BaseVersion` the user has seen (`with { BaseVersion = volume.Version }`), so that the server still logs a conflict.
4. `SendAsync`, whose order becomes: dispatch the commands; determine `isAssigned` as today; if it is assigned, `assignment.CoverImageId` is set and the store shows the volume without a cover, dispatch `VolumeCommands.SetCover(<volume of the store>, id)` in a request of its own; then `EndAssignment` and `ReceiveAssigned` as today.

Decisions:

- **Own request for `SetVolumeCover`, not in the batch as in `CreateAsync`.** The server applies every command of a request on its own. If `UpdateVolume` is rejected, for example with `DuplicateIsbn` because another device was faster, a `SetVolumeCover` in the same request would still give the volume the cover of an ISBN it did not get. For a created volume this cannot happen, because the volume does not exist then. `CreateAsync` therefore stays unchanged.
- **Cover stored before the assignment, not after it.** If the app is closed while a slow cover is loading, the scan is still open. The other way round the scan would be resolved and the volume not received.
- **`EndAssignment` after the cover.** The assignment counts as running until then, so a scan of the same ISBN changes nothing and the volume is received with its current version.
- **Repetition:** `RetryAsync` uses `SendAsync` too, so a repeated assignment still adds the cover. An unanswered `SetVolumeCover` is not repeated; if the store then shows no cover, the result reports it with the existing `isCoverMissing`.
- **Rejected alternative:** a new command that assigns ISBN, cover and release date atomically and lets the server fill only gaps. It would also close the last race, a change of another device no pull has delivered yet, but needs a shared command, validation, a server handler and a projection. Concept 9 accepts this race (last write wins), and today's `UpdateVolume` already has it.

**`Volumes/VolumeCommands.cs`**: `AssignIsbn(VolumeDto volume, string isbn, DateOnly? releaseDate)` sets `ReleaseDate = volume.ReleaseDate ?? releaseDate`.

**`Scan/ReceiveResult.cs`, `Scan/ScanSession.cs`**: only the documentation comments of `IsCoverMissing`/`isCoverMissing` change, which say "created without the cover". The card already shows the cover of the volume and the message. Update the class and member comments of `VolumeAssigner` ("keeps all its other values", "covers of new volumes") as well.

**CSS**: none expected; `.isbn-assignment p` already removes the margins. The layout check decides.

### Data and migrations
_None._

### Localization and configuration
In `src/Tsundoku.Shared/Localization/SharedResources.resx` and `SharedResources.de.resx`. No settings.

| Key | en | de |
|---|---|---|
| `IsbnAssignment.AddsCover` *(Q1)* | The volume also gets this cover. | Der Band erhält auch dieses Cover. |
| `IsbnAssignment.AddsReleaseDate` *(Q1)* | The volume also gets this release date. | Der Band erhält auch dieses Erscheinungsdatum. |
| `IsbnAssignment.AddsCoverAndReleaseDate` *(Q1)* | The volume also gets this cover and this release date. | Der Band erhält auch dieses Cover und dieses Erscheinungsdatum. |
| `IsbnAssignment.CoverMissing` (changed, so that it fits created and existing volumes) | The cover could not be added. You can add one on the page of the volume. | Das Cover konnte nicht hinzugefügt werden. Du kannst es auf der Seite des Bandes hinzufügen. |

Three complete sentences instead of a composed one, because the grammar differs per language.

### Concept and documentation
- `docs/concept.md`
  - 7.1, last item: a volume that is already received gets the ISBN and the values it lacks, and keeps `ReceivedAt`.
  - 8.2, paragraph **Covers**: replace "An existing volume keeps the cover it has, also if it has none" by the new rule: an existing volume gets the cover only if it has none.
  - 8.4, **Proposal for an unknown ISBN**: new item after "Volume" for existing volumes: a missing cover and, if the source knows the day, a missing release date are taken over with the assignment; the form says so; existing values never change; a cover the app could not show is not taken over; if the cover cannot be stored, the ISBN is assigned all the same and the result says so.
  - 10, row `/scan`: the form says which values an existing volume also gets.
- `docs/architecture.md`, *Unresolved scans*, `VolumeAssigner`: steps 2 and 3, with the reason for the separate request and for the order.

### Tests
`tests/Tsundoku.Client.Tests/Features/Scan/ScanPageAssignmentTests.cs`

- Fixture: `_volume` has neither cover nor release date today, and the stubbed lookup has a cover. Give `_volume` both values. The existing tests then keep their exact expectations, including "no `PUT`" in `ProposedVolumeIsAssignedAndReceived`, which becomes the proof that existing values stay; add cover and release date to its assertions. Use a lookup with a full, different date there, otherwise the release date proves nothing. New tests remove the values they need missing.
- `GapsOfVolumeAreFilled` (theory: both, cover only, release date only): hint; sent commands `UpdateVolume ResolveUnresolvedScan`, then `SetVolumeCover` if expected, then `MarkVolumeReceived`; the path of the `PUT` contains the ID the volume gets; final cover, date, ISBN and status; `SetVolumeCover` is based on the version the store shows after the assignment.
- `IncompleteReleaseDateIsNotTakenOver`: year only, or year and month: no hint about the date, `ReleaseDate` stays `null`.
- `HiddenCoverIsNotTakenOver`: `onerror` of the image removes the cover from the hint; no `PUT`.
- `FailedCoverStillAssignsIsbn`: `PUT` answers 502: ISBN and release date are assigned, the volume is received, no `SetVolumeCover`, the result shows the changed `CoverMissing` text.
- `RejectedAssignmentAddsNoCover`: `UpdateVolume` rejected with `DuplicateIsbn` after the cover was stored: no `SetVolumeCover` is sent, the volume keeps no cover.
- `ValuesAddedMeanwhileAreKept`: while the `PUT` is held back, a pull delivers the volume with a cover and a release date: no `SetVolumeCover`, `UpdateVolume` carries the delivered date.
- `RepeatedAssignmentAddsCover`: the answer is lost, "Try again" assigns and then adds the cover with the ID stored before.
- `ReceivedVolumeGetsMissingValues`: a received volume gets both and keeps `ReceivedAt`; no `MarkVolumeReceived`.
- `ChangedOfferLocksButtons`: choosing another existing volume with other gaps locks the submit button for a moment.
- `FailedCoverStillCreatesVolume` and `MissingVolumeIsCreatedWithCover` check the old text `CoverMissing`; adapt the text only.

`tests/Tsundoku.Client.Tests/Features/Volumes/VolumeCommandsTests.cs`: extend `AssigningIsbnKeepsOtherValues` with a passed date that is ignored; new `AssigningIsbnAddsMissingReleaseDate`.

`tests/Tsundoku.Server.Tests/Features/Metadata/IsbnAssignmentApiTests.cs` (integration): adapt the call of `AssignIsbn`; new `GapsOfVolumeAreFilled`: after the assignment with a release date and the following `SetCover` with a stored cover, both are applied without a conflict and a pull returns both values.

### Out of scope
- Entering or scanning an ISBN on `/volumes/{id}`: it runs no lookup, and the issue is about assigning scanned ISBNs with a lookup on the screen.
- Scanning an ISBN a volume already has: no lookup, by design of the receive mode.
- Values for volumes whose ISBN was assigned earlier.

### Open questions
**Q1: Are the values taken over with the assignment, or chosen separately?** The issue leaves this open, and it decides what the user sees.

- **A, with the assignment, announced in the form (recommended).** Below the selected volume the form says, for example, "The volume also gets this cover and this release date." One tap on "Assign and receive" does everything. A cover the user does not want has to be removed on the page of the volume afterwards. It is the same behavior as for a created volume, keeps scanning a pile of books at one tap per book, and only fills empty fields.
- **B, preselected checkboxes.** "Take over the cover" and "Take over the release date" appear for the values the volume lacks. The user can leave one out before the assignment; otherwise still one tap. The form gets up to two more controls on a phone.
- **C, a separate step after the assignment.** The result offers a button that adds the values. Nothing is taken over without an extra tap per book, and the values are lost if the next book is scanned first.

With A, the German and English texts in the table above are to be confirmed too, including the changed text for a cover that could not be stored.

If the answer is B, the hint becomes two checkboxes with the same conditions, their values are passed to `AssignAsync`, and the three `Adds…` texts become two labels; everything below the component stays. C needs a revision of the plan.

### Notes
- Concept 8.2 contradicts the issue today ("also if it has none"); the issue explicitly asks to change it.
- While an assignment is unanswered, a new scan of the book gives the assignment up if the store already shows the ISBN (existing behavior). The cover is then not added; the page of the volume offers it.
- A cover stored for an assignment that is then rejected stays unassigned in the database, as for a created volume today.
- The time for storing the cover now also passes before an existing volume is assigned. In the normal case the image is still in the memory cache of the server, because the form has just shown it.

### Revision
_N/A._

### Follow-up candidates
_None._

## #126

### Goal
If the large cover of Open Library cannot be downloaded or is no valid image, the user sees and stores the smaller cover of Google Books instead of none. As long as the large cover works, nothing changes.

### Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| Preferred cover cannot be downloaded, another source has one: it is shown and stored | `MetadataProviderChain` keeps the replaced address in `FallbackCoverImageUrl`; both endpoints try it second | `MetadataProviderChainTests.LargerCoverReplacesSmallerOne`, `MetadataCoverApiTests.SmallerCoverReplacesUnavailableOne` |
| Preferred cover can be downloaded: nothing changes | The fallback is only requested after a `CoverImageException` | `MetadataCoverApiTests.SmallerCoverIsNotLoadedNeedlessly`; existing `CoverLoadsLikeAnImage`, `VolumeGetsCoverOfLookup` |
| No cover can be downloaded: 502 | The common helper of the endpoints answers 502 after the last address | `MetadataCoverApiTests.UnavailableCoversAreReported`; existing `MissingCoverIsReported` |
| English; format, warnings, tests | Whole run | Whole run |

### Approach
**`src/Tsundoku.Shared/Features/Metadata/IsbnMetadataResponse.cs`**: new property `public required string? FallbackCoverImageUrl { get; init; }`: HTTPS address of a smaller cover at another source, used if the image of `CoverImageUrl` cannot be downloaded, `null` if there is none.

- **Why `required` although it can be `null`:** this is how entries cached before the change are handled. Their JSON lacks the property, so `MetadataCache.FindAsync` gets a `JsonException` and treats them as not cached; the next lookup replaces them. That is the documented rule for a change of `IsbnMetadataResponse` ("needs no migration") and has a precedent in `SetVolumeCoverCommand.CoverImageId`. The cost is one new lookup per cached ISBN. An optional property would leave the old entries without a fallback for up to 30 days and so miss the first criterion; a migration emptying the cache would do the same as `required` with more code. State the reason in the remarks of the property. New entries contain the property also when it is `null`, because neither the cache nor the API omits `null` values (no `WhenWritingNull` in `src`).
- All creations of the record have to set it. Providers set `null`: `DnbRecordMapper` (two places), `GoogleBooksMetadataProvider`, `OpenLibraryMetadataProvider`. Tests: `MetadataClientTests`, `ScanPageAssignmentTests`, `VolumeProposalsTests`.

**`src/Tsundoku.Server/Features/Metadata/MetadataProviderChain.cs`**: where a later cover replaces the one of the result, set `FallbackCoverImageUrl = metadata.CoverImageUrl` in the same `with` expression. It stays `null` if there was no smaller cover. The order and number of the requests to the providers do not change. `HasFailures` does not change either, see Notes.

**`src/Tsundoku.Server/Features/Metadata/MetadataEndpoints.cs`**: both endpoints do the same with a different last step, so one private helper replaces their duplicated ends:

```csharp
private static async Task<IResult> UseCoverAsync(MetadataLookupResult result, Func<Uri, Task<IResult>> useCoverAsync)
```

It answers with `CreateMissingResponse(result)` if there is no `CoverImageUrl`; otherwise it calls the delegate with `CoverImageUrl` and, after a `CoverImageException`, with `FallbackCoverImageUrl` if there is one; after the last exception it answers 502. `GetCoverAsync` passes download, headers and bytes, `StoreCoverAsync` passes `StoreFromUrlAsync`.

- "Cannot be downloaded" includes an invalid or too large image, as `CoverImageException` does today: for the user the cover is missing either way.
- `CoverImageDownloader` and `CoverImageService` do not change. The stored `Source` is the address that was really used, and the downloader already logs every failed address as a warning.
- The addresses still only come from the server's own lookup.
- `Cache-Control` of a delivered fallback stays one day. The limit exists because a later lookup can find another cover, which is the same case.

The client does not change: `CoverImageUrl` is still set exactly when there is a cover.

### Data and migrations
_None._ The cache stores JSON; see the decision about `required`.

### Localization and configuration
_None._

### Concept and documentation
- `docs/concept.md`, 8.2
  - Paragraph on the order of the providers: if the cover of Open Library replaces another one, the address of the smaller one is kept as a fallback.
  - Paragraph after the endpoints: if the preferred cover cannot be downloaded or is invalid, both endpoints use the smaller one; only if there is none or it fails as well, the answer is `502`.
  - Paragraph about the cache: a result with a cover of Open Library is also cached if a provider with a smaller one failed meanwhile, so it then has no fallback.
- `docs/architecture.md`, *Metadata*: the chain keeps the replaced address in `FallbackCoverImageUrl`; both endpoints try it after the preferred one; the property is `required`, so that entries without it count as not cached.

### Tests
First the failing ones, all in `tests/Tsundoku.Server.Tests/Features/Metadata`:

- `MetadataProviderChainTests`: `LargerCoverReplacesSmallerOne` expects `FallbackCoverImageUrl = GoogleBooksCoverUrl` for both first sources. `OnlyCoverIsKept`, `FailureOfLargerSourceKeepsSmallerCover` and `FailureWhileLookingForCoverKeepsResult` compare the whole record and so prove that it is `null` otherwise. These run without a database.
- `MetadataCoverApiTests` (integration), with `FakeMetadataServer.GoogleBooksHandwrittenAnswer` (same ISBN, cover `https://books.google.com/books/content?id=abc&zoom=1`) and the recording of Open Library:
  - `SmallerCoverReplacesUnavailableOne` (theory: 404 or 503 of the image, connection failure, no valid image): `GET` returns the small image with the usual cache header, `PUT` answers 201, the stored cover has the small image and the address of Google Books as `Source`.
  - `SmallerCoverIsNotLoadedNeedlessly`: with both available, `GET` and `PUT` use the large one and the address of Google Books is never requested.
  - `UnavailableCoversAreReported`: both fail: `GET` and `PUT` answer 502 without `Cache-Control`, both addresses were requested, nothing is stored.
- `MetadataLookupServiceTests` (integration): a cached result keeps the fallback; `UnreadableContentIsReplaced` gets another case, a complete entry in the format without the property.

### Out of scope
- More than one fallback: besides Open Library only Google Books has covers.
- Asking the providers again because a download failed: see Notes.

### Open questions
_None._

### Notes
- Google Books only returns results with an API key (concept 8.2), so an installation without one never has a fallback.
- If Google Books fails during the lookup and Open Library has a cover, the result is still cached, now without a fallback, for up to 30 days. Not caching it would be stricter, but with an invalid key or an exhausted quota no result with a cover would be cached any more, and every cover request would ask all sources again. It also would change the case "the preferred cover can be downloaded".
- Failed downloads are not cached, so every request tries the large cover first. In the worst case, when it times out (30 seconds), the small one follows only then. Together with an uncached lookup (at most 30 seconds) this stays below the 100 seconds after which the client gives up.
- If a `PUT` with the same ID is repeated and the other cover is used the second time, the answer is 409 as for any other image. The client never repeats it with the same ID.

### Revision
_N/A._

### Follow-up candidates
_None._

## Whole run

**Order of work:** #126 first. It changes `IsbnMetadataResponse`, which the client tests of #125 create.

**Checks before the handover of the implementer:** `reihitsu-format --force` over the changed paths and `--check`, `dotnet build -c Release` without warnings (clean at the commit above), and `dotnet test -c Release --filter "Category!=Integration"`.

**Integration tests:** the endpoint and cache tests of #126 need PostgreSQL. Docker is not available here, so CI is their proof. PostgreSQL 16 binaries exist in `/usr/lib/postgresql/16/bin`; whether the tests run against them instead of the `postgres:19` image was not tried. Anyone who tries must keep the needed change of `PostgreSqlFixture` uncommitted and say so in the handover.

**Layout check in Chromium (required by the maintainer):** the implementer does it, the reviewer repeats it independently. Scripts and screenshots stay outside the repository.

- Setup: `dotnet publish src/Tsundoku.Client -c Release` into a directory outside the repository, served by a small static server with a fallback to `index.html`. It sends the Content Security Policy of `SecurityHeadersMiddleware`, because that policy blocks inline styles and foreign images. `/api` is stubbed: `account/me`, `sync/changes`, `sync/commands`, `metadata/isbn/{isbn}`, `metadata/covers/{isbn}` (GET and PUT), `covers/{id}`. Block service workers in Playwright.
- Language: `CurrentUserResponse.Culture` of the stub and the storage key `tsundoku.culture` both `de` or both `en`.
- No camera is needed: `/scan?isbn=<isbn>` opens the assignment if `sync/changes` contains an open `UnresolvedScan` of the ISBN.
- Sizes: phone 390 x 844 and desktop 1280 x 800, each in German and English.
- States, each in all four combinations:
  1. existing volume without cover and release date (longest hint),
  2. existing volume without a cover only, and one without a release date only,
  3. existing volume with both (no hint),
  4. new volume (no hint, form as before),
  5. result after the assignment, with the new cover,
  6. result after a cover that could not be stored (`CoverMissing`).
- Pass if: there is no horizontal scrolling (`document.documentElement.scrollWidth <= clientWidth`), no text is cut off or overlaps, the hint is completely visible between the selection and the button, the submit button can be reached above the bottom navigation, the text is in the right language without a visible resource key, and the console shows no error or policy violation. The handovers list combination and result.
