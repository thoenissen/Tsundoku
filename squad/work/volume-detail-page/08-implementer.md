Role: implementer
Commit: 344d9f26d3435b0af9ff911656f7a98918d048c1
Verdict: done

## Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Sync/CollectionPage.cs`, `SubmissionOutcome.cs` (new) | Base class with sending, retry, visit and lock, extracted from `SeriesDetailPage`; `PrepareAndSubmitAsync` for the cover upload | Changes are applied via commands |
| `src/Tsundoku.Client/Features/Series/SeriesDetailPage.razor(.cs)` | Inherits from `CollectionPage`; no visible change | Refactoring (own commit `4adf6c9`) |
| `src/Tsundoku.Shared/Features/Volumes/Isbn13.cs` (new), `Features/Sync/SyncCommandValidator.cs` | Length, prefix and check digit; used by client and server | Invalid ISBNs are rejected |
| `src/Tsundoku.Shared/Features/Volumes/SetVolumeCoverCommand.cs` (new), `Features/Sync/SyncCommand.cs` | New command with a required, nullable `CoverImageId` | Cover upload |
| `src/Tsundoku.Shared/Features/Covers/CoverLimits.cs` (new), `src/Tsundoku.Server/Features/Covers/CoverExtensions.cs` | Size limit shared with the client | Cover upload |
| `src/Tsundoku.Server/Features/Volumes/VolumeCommandHandler.cs`, `Features/Sync/SyncCommandExecutor.cs` | `SetCoverAsync`; an unknown or deleted cover is `Rejected` with `CoverNotFound` | Maintainer comment |
| `src/Tsundoku.Client/Features/Sync/CommandProjection.cs` | Case for the new command | Cover upload |
| `src/Tsundoku.Client/Features/Covers/` (new) | `CoverClient`, `CoverUploadStatus` | Cover upload |
| `src/Tsundoku.Client/Features/Volumes/` | `VolumeDetailPage` replaces the placeholder; new `VolumeForm`, `VolumeInput`, `VolumeCommands`, `VolumeText`, `VolumeStatusButtons`, `DeleteVolumeConfirmation`, two enums; `VolumeSelectionBar` and `VolumeTile` use the shared parts | All values, status, deletion |
| `src/Tsundoku.Client/Program.cs`, `wwwroot/css/app.css` | Registration of `CoverClient`; styles | Page |
| `src/Tsundoku.Shared/Localization/SharedResources(.de).resx` | The 24 keys of the plan | UI texts in `en` and `de` |
| `docs/concept.md` (6.2, 9, 10), `docs/architecture.md` | As planned | Documentation |

No migration, no setting.

## Deviations from the plan

Small internal ones only:

- `CommandProjection.Apply` exceeded the limit of 60 lines (`RH2008`) with the new case, so the volume commands moved to a private method `ApplyToVolume`.
- `VolumeInput.ParseIsbn` removes every dash character, not only the ASCII hyphen, because a copied ISBN can contain non-breaking hyphens.
- `DeleteVolumeConfirmation` receives the title of the volume instead of the volume.
- The date field has `max="9999-12-31"`. A year with more digits cannot be converted, and the field would silently return to the previous date.
- `CancelledFileChooserChangesNothing` compares with `MarkupMatches`, as the note in `07-plan-reviewer.md` suggests.

The prompt carried no intended solution, cause or verdict.

## Tests

- New: `Isbn13Tests`, `VolumeInputTests`, `CoverClientTests`, `VolumeDetailPageTests` with every test the plan names.
- Added beyond the plan in `VolumeDetailPageTests`: `RunningUploadBlocksFurtherChanges`, `RunningDeletionShowsLoadingIndicator`, `RejectedChangeIsReported`, `VolumeDeletedInMeantimeIsReported`.
- Extended as planned: `SyncTestData`, `SyncCommandSerializationTests`, `SyncCommandValidatorTests`, `CommandProjectionTests`, `SyncCommandFactory`, `SyncCommandApiTests`, `RecordedRequest`, `StubHttpMessageHandler`.
- `SeriesDetailPageTests` is unmodified and passes.
- Reproduction of the maintainer comment: without the check in `SetCoverAsync`, `SyncCommandApiTests.UnknownCoverOfVolumeIsRejected` fails with `Expected: OK, Actual: InternalServerError`; with the check it passes.
- Apart from this reproduction, tests and production code were written together. They were not run against missing production code first.

## Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | 0 of 348 files need formatting |
| `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test -c Release --filter "Category!=Integration"` | `Tsundoku.Client.Tests` 448 passed, `Tsundoku.Server.Tests` 230 passed |
| Client tests 12 times in a row, because some depend on delayed answers | 448 passed each time |

Docker is not available, so the integration tests cannot run in the repository as they are. As a substitute, a scratch copy of commit `344d9f2` ran against a local PostgreSQL 16 (the repository uses 19), with only `PostgreSqlFixture` changed to connect to it:

- All of `Tsundoku.Server.Tests` without `ContainerImageTests`: 388 passed, 1 failed. The failure is `PostgreSqlContainerTests.ContainerExecutesQueries`, which starts a container itself.
- An earlier run failed in several tests with `too many clients already`; it passed after raising `max_connections` of the local server from 100 to 600.
- `ContainerImageTests` did not run. CI has to confirm it and the run on PostgreSQL 19.

Not checked: the page in a real browser. bUnit replaces the browser and the script of `InputFile`, so the layout, leaving the page during an upload, and cancelling the file chooser are only covered as far as bUnit simulates them.

## Repairs

_N/A._

## Follow-up candidates

_None._ beyond the one in `06-planner.md`.
