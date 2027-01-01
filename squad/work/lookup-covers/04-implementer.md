Role: implementer
Commit: d6d3f5e
Verdict: done

## #125

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Scan/IsbnAssignment.razor(.cs)` | `OffersCover`, `OfferedReleaseDate` and `OfferText`; one hint above `NumberHasOtherIsbn`; both offers are passed to the assigner and are part of `GetLayout()` | cover, release date, existing values |
| `src/Tsundoku.Client/Features/Scan/VolumeAssigner.cs` | `AssignAsync(isbn, volume, takesCover, releaseDate)` stores the cover first, reads the volume again and keeps the seen `BaseVersion`; `SendAsync` sends `SetVolumeCover` in its own request after the ISBN, only if the store shows no cover; `GetFullDate` is public | all |
| `src/Tsundoku.Client/Features/Scan/UnresolvedScanAssignment.cs` | `CoverImageId`, kept for a repetition | cover |
| `src/Tsundoku.Client/Features/Volumes/VolumeCommands.cs` | `AssignIsbn` with `releaseDate`, which only fills a gap | release date, existing values |
| `src/Tsundoku.Client/Features/Volumes/VolumeDetailPage.razor` | Passes `null`, so its behavior is unchanged (review note 1) | - |
| `src/Tsundoku.Client/Features/Scan/ReceiveResult.cs`, `ScanSession.cs` | Documentation comments only | - |
| `src/Tsundoku.Shared/Localization/SharedResources(.de).resx` | Three new keys and the changed `IsbnAssignment.CoverMissing`, with the confirmed texts | UI texts |
| `docs/concept.md` 7.1, 8.2, 8.4, 10; `docs/architecture.md`, *Unresolved scans* | New rules; what undoing keeps (note 6); order, separate request and the window between the requests (note 4) | concept |

Review note 3: if the volume has got another ISBN while the cover was being stored, the confirmed ISBN replaces it and the server logs the conflict. The comment in `AssignAsync` says so.

### Deviations from the plan
- `RepeatedAssignmentAddsCover` is a theory: the server has stored the commands before the answer was lost, or not.
- `GetFullDate` moved to the start of the methods, because the analyzer requires static members first.

### Tests
- New in `ScanPageAssignmentTests`: `GapsOfVolumeAreFilled` (3 cases), `IncompleteReleaseDateIsNotTakenOver` (2), `HiddenCoverIsNotTakenOver`, `FailedCoverStillAssignsIsbn`, `RejectedAssignmentAddsNoCover`, `ValuesAddedMeanwhileAreKept`, `RepeatedAssignmentAddsCover` (2), `ReceivedVolumeGetsMissingValues`, `ChangedOfferLocksButtons`.
- New: `VolumeCommandsTests.AssigningIsbnAddsMissingReleaseDate`, `IsbnAssignmentApiTests.GapsOfVolumeAreFilled` (integration).
- Changed: the fixture volume has a cover and a release date; `ProposedVolumeIsAssignedAndReceived` uses a lookup with other values and checks that the existing ones stay; `AssigningIsbnKeepsOtherValues` passes a date that is ignored; `FailedCoverStillCreatesVolume` and `MissingVolumeIsCreatedWithCover` check the new text.
- Before the implementation (only the new parameter of `AssignIsbn` existed and was ignored), 15 cases failed: all new client tests and `FailedCoverStillCreatesVolume`. The integration test was not run before the implementation.

### Repairs
_N/A._

### Follow-up candidates
_None._

## #126

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Metadata/IsbnMetadataResponse.cs` | `required string? FallbackCoverImageUrl`; the remarks give the reason for `required` | shown and stored |
| `src/Tsundoku.Server/Features/Metadata/MetadataProviderChain.cs` | Keeps the replaced address; comments updated (note 8) | shown and stored |
| `src/Tsundoku.Server/Features/Metadata/MetadataEndpoints.cs` | Common helper `UseCoverAsync`: preferred address, then the fallback after a `CoverImageException`, then 502; comments updated (note 8) | all |
| `DnbRecordMapper.cs`, `GoogleBooksMetadataProvider.cs`, `OpenLibraryMetadataProvider.cs` | Set the property to `null` | - |
| `docs/concept.md` 8.2; `docs/architecture.md`, *Metadata* | Fallback, 502, cache | concept |

### Deviations from the plan
_None._

### Tests
- New: `MetadataCoverApiTests.SmallerCoverReplacesUnavailableOne` (404, 503, no valid image, connection failure), `SmallerCoverIsNotLoadedNeedlessly`, `UnavailableCoversAreReported`; `MetadataLookupServiceTests.SmallerCoverIsCached`.
- Changed: `MetadataProviderChainTests.LargerCoverReplacesSmallerOne` expects the fallback; `UnreadableContentIsReplaced` has a complete entry in the old format as another case.
- Before the fix (the property existed but was always `null`), 8 cases failed: `LargerCoverReplacesSmallerOne` (2), `SmallerCoverReplacesUnavailableOne` (4), `UnavailableCoversAreReported`, `SmallerCoverIsCached`. `SmallerCoverIsNotLoadedNeedlessly` passed before as well, because it protects the existing behavior.

### Repairs
_N/A._

### Follow-up candidates
_None._

## Whole run

### Checks run
| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --force -- <changed paths>` | done |
| `dotnet tool run reihitsu-format --check` | `0 of 640 file(s) need formatting.`, exit code 0 |
| `dotnet build -c Release` | 0 warnings, 0 errors |
| `dotnet test -c Release --filter "Category!=Integration"` | client 1295 passed, server 493 passed, 0 failed |
| Server tests with integration tests against a local PostgreSQL 16, without `ContainerImageTests` and `PostgreSqlContainerTests` | 808 passed, 0 failed |

Integration tests: Docker is not available. `PostgreSqlFixture` was replaced temporarily so that it used PostgreSQL 16 from `/usr/lib/postgresql/16/bin`; this change was not committed. A first run over all server tests had 35 failures: 12 in the two excluded classes, which need Docker, and 23 in `SyncCommandApiTests`, `SetupApiTests` and `AniListLinkApiTests`. The server log showed `too many clients already` at 300 connections, because all classes shared one server. These three classes passed when run alone, and the whole run passed with a limit of 2000 connections.

Not verified here: the integration tests against the image `postgres:19`, and the two classes that need Docker. CI runs them.

### Layout check in Chromium
Chromium 159.0.8154.112, published client, Content Security Policy read from `SecurityHeadersMiddleware`, stubbed `/api`, service workers blocked. Phone 390 x 844, desktop 1280 x 800.

| State | Phone de | Phone en | Desktop de | Desktop en |
|---|---|---|---|---|
| 1. Cover and release date missing | pass | pass | pass | pass |
| 2a. Only the cover missing | pass | pass | pass | pass |
| 2b. Only the release date missing | pass | pass | pass | pass |
| 3. Nothing missing, no hint | pass | pass | pass | pass |
| 4. New volume, no hint | pass | pass | pass | pass |
| 5. Result with the new cover | pass | pass | pass | pass |
| 6. Result after a cover that could not be stored | pass | pass | pass | pass |
| 7. Hint together with "already has another ISBN" (note 5) | pass | pass | pass | pass |

- Checked by script: no horizontal scrolling; nothing outside the page, cut off or overlapping; exact text of the hints in the language; hints between the selection and the button; hints and button not covered by the navigation; no visible resource key; no policy violation; no unexpected console message. For 5 and 6 also the values stored by the stub, and the loaded or missing cover.
- Two deliberately broken layouts (hint too wide, hint too low) were found by the script.
- All 32 screenshots were also looked at.
- Ignored console messages: the two warnings caused by blocking the service worker, and in state 6 the browser's message about the stubbed 502.
- The text of a selected entry that is too long for its list is cut off on the phone. That is the behavior of the native list and not new.
- Not checked: the dark theme, other browsers, real devices.
- No CSS change was necessary.

### For the review notes of the pull request
- Note 2: "Try again" sends the stored `UpdateVolume` again. A value the volume got between the lost answer and the repetition is overwritten if the first request was never applied. This is the existing behavior of a repetition; it now also applies to the looked-up release date.
- Note 7: the new endpoint behavior is only proved by integration tests. They ran here against PostgreSQL 16 as described above, and run in CI against the real image.
