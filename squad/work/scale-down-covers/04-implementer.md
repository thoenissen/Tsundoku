Role: implementer
Commit: b91fa5ad3a7dbc4355ef84d4fe6338c6680162df
Verdict: done

## #85

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/wwwroot/js/app.js` | New function `tsundoku.covers.scaleDown`: at most 1600 pixels per edge, white background, JPEG with quality 0.85, `null` for undecodable data | Photo above 5 MB is stored scaled down; unsupported file is reported |
| `src/Tsundoku.Client/Features/Covers/CoverClient.cs` | Takes `IJSRuntime`; constants `ScaleDownFunction`, `MaxSourceSize` (50 MB), `MaxScaledLength` (1600); a file above the limit is checked for size and declared type, read into memory, scaled down and sent as `image/jpeg` | Scaled down; unchanged within the limit; reported; saved after leaving |
| `src/Tsundoku.Client/Features/Covers/CoverUploadStatus.cs` | Comment of `Refused` | Documentation |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `SharedResources.de.resx` | Value of `VolumeDetail.CoverHint` | UI texts in `en` and `de` |
| `docs/concept.md` (6.2, 10), `docs/architecture.md` (*Covers*) | Client behavior, its limits, and why `RequestImageFileAsync` is not used | Documentation |

Notes of the plan review:
- 1: the leaving test waits for a signal from the matcher of `JSInterop.Setup`; `StartUpload` has an overload with content and type.
- 2: `ReadAsync` copies into one array of the file size. It uses `CopyToAsync` into a `MemoryStream` over that array instead of `ReadExactlyAsync`, so that the file is read in small parts. A file with fewer bytes than announced counts as unreadable.
- 3: the declared media type is compared without regard to case. No test covers this.

### Deviations from the plan
_None._ The change to `ReadAsync` above follows note 2 of the plan review.

### Tests
- `CoverClientTests`: new `LargeImageIsScaledDown`, `ImageWithinLimitIsSentUnchanged`, `UnreadableLargeImageIsRefused`, `UnsupportedLargeFileIsRefused`, `TooLargeSourceIsRefused`.
- `VolumeDetailPageTests`: new `LargePhotoIsStoredScaledDown`, `LargePhotoChosenBeforeLeavingIsAssigned`, `CoverHintIsShown`; `RefusedCoverIsNotAssigned` sets the function up to return `null`, its assertions are unchanged.
- Before the change, with only the three constants added so that the tests compile, 8 cases failed: `LargeImageIsScaledDown` (3), `UnreadableLargeImageIsRefused` (2, function not invoked), `LargePhotoIsStoredScaledDown`, `LargePhotoChosenBeforeLeavingIsAssigned` and `CoverHintIsShown`. The others passed and guard against regressions.

### Follow-up candidates
_None._

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --force -- <changed .cs files>`: `Formatted 0 of 4 file(s)`; `reihitsu-format --check` over the repository: exit code 0.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 465 passed, `Tsundoku.Server.Tests` 230 passed, none failed or skipped. The integration tests did not run, because Docker is not available.
- Browser check in Chrome: the published client (`dotnet publish src/Tsundoku.Client -c Release`) with the Content Security Policy of the server and a stubbed API, driven by Playwright from a scratch directory. Each file was chosen on `/volumes/{id}`; every stored one was followed by one `SetVolumeCover` command.

| File | Result |
|---|---|
| PNG, 4.9 KB | uploaded byte for byte as `image/png` |
| JPEG, 9.2 MB, 4000 x 3000, EXIF orientation 6 | JPEG 1200 x 1600, 0.67 MB, upright, no orientation tag |
| PNG, 6.7 MB, partly transparent | JPEG 1600 x 1600, 1.4 MB, transparent area white |
| WebP, 8.2 MB, 4000 x 2500 | JPEG 1600 x 1000, 0.56 MB |
| JPEG, 35 MB, 48 MP | JPEG 1600 x 1200, 1.2 MB, 1.4 s |
| JPEG padded to exactly 50 MB | scaled down and stored, 1.3 s |
| JPEG padded to 50 MB + 1 byte | refusal message, no upload |
| 6 MB of random bytes named `.jpg` | refusal message after 0.2 s, no upload |
| 9.2 MB JPEG, page left while decoding was delayed by 2 s | no upload before leaving; afterwards the same scaled JPEG was uploaded and assigned to the original volume |

Not checked: Safari and Firefox (not available), and a phone.

### Repairs
_N/A._
