Role: planner
Commit: 96d97afc8103bcd5d62499c0df294ffa52c5f762
Verdict: open questions

## #85

### Goal

A user can choose a phone photo above 5 MB as the cover of a volume. The browser scales it down before the upload, so no other app is needed. Images of up to 5 MB are uploaded byte for byte as before, and files that are no supported image still end with the existing message. The limit of the server does not change.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A photo above 5 MB can be chosen and is stored scaled down | `CoverClient.UploadAsync` passes it to the new JavaScript function `tsundoku.covers.scaleDown` and uploads the returned JPEG | `CoverClientTests.LargeImageIsScaledDown`, `VolumeDetailPageTests.LargePhotoIsStoredScaledDown`; the JavaScript itself by the browser check under *Tests* |
| An image within the limit is uploaded unchanged | The function is only called when `file.Size > CoverLimits.MaxImageSize` | `CoverClientTests.ImageWithinLimitIsSentUnchanged`; existing `VolumeDetailPageTests.UploadedCoverIsAssigned` |
| A file that is not a supported image is still reported | Declared type is checked before scaling; an undecodable file makes the function return `null`; both give `CoverUploadStatus.Refused` | `CoverClientTests.UnreadableLargeImageIsRefused`, `CoverClientTests.UnsupportedLargeFileIsRefused`; existing `VolumeDetailPageTests.RefusedCoverIsNotAssigned` |
| A chosen cover is still saved if the user leaves the page during the upload | The original is read into memory first, as today; scaling works on that copy and does not need the input element | `VolumeDetailPageTests.LargePhotoChosenBeforeLeavingIsAssigned`; existing `CoverChosenBeforeLeavingIsAssigned`; browser check |
| English code, comments, documentation | All changes | Review |
| Formatted, warning-free, tested | Commands in `AGENTS.md` | Reviewer's final run |
| New UI texts in `en` and `de` | No new key. The text of one existing key changes in both files, if question 1 is answered that way | Hint assertion in `VolumeDetailPageTests` |

### Approach

**Decision: an own JavaScript function instead of `IBrowserFile.RequestImageFileAsync`.** The issue mentions that method as a possibility, not as a requirement. It fails two criteria. Established with a scratch Blazor WebAssembly 11.0.1 app in Chrome 159:

| Case | `RequestImageFileAsync` | Read first, then own function |
|---|---|---|
| 6 MB of random bytes named `.jpg` | No result after 20 s: `toImageFile` in `blazor.webassembly.js` has an `onerror` handler that never settles its promise. The page would stay locked without a message | Refused after 0.1 s |
| Input element removed while the image is converted (conversion delayed by 2 s to hit the moment reliably) | `JSException: Cannot read properties of null (reading '_blazorFilesById')`, so the photo is lost: reading the result looks the element up again | Stored |

A timeout would hide the first problem but not solve the second.

**Files**

- `src/Tsundoku.Client/wwwroot/js/app.js`: add `tsundoku.covers = { scaleDown(data, contentType, maxLength) }`, an async function next to `tsundoku.connectivity`. It returns a `Uint8Array` with a JPEG, or `null` if the data cannot be read as an image. Steps:
  - create an object URL for a `Blob` of the data, load it into an `Image`, `await image.decode()` (rejects for undecodable data)
  - ratio `min(1, maxLength / naturalWidth, maxLength / naturalHeight)`; canvas edges rounded, at least 1 pixel
  - fill the canvas white first, because JPEG has no transparency and transparent areas would become black; set `imageSmoothingQuality` to `high`; draw
  - `toBlob` as `image/jpeg` with quality 0.85; a `null` blob gives `null`
  - revoke the object URL in `finally`; every path must settle
- `src/Tsundoku.Client/Features/Covers/CoverClient.cs`:
  - constructor takes `IJSRuntime` in addition to `HttpClient`. It is already registered in the app and by bUnit, so `Program.cs` and `ClientTestContext` do not change
  - constants: `public const string ScaleDownFunction = "tsundoku.covers.scaleDown"` (pattern of `ConnectivityService.SubscribeFunction`), `public const int MaxSourceSize` = 50 MB (question 2), `public const int MaxScaledLength = 1600`
  - `UploadAsync`: refuse an unparsable content type as today. For a file above `CoverLimits.MaxImageSize`, also refuse it without reading if it is above `MaxSourceSize` or its declared media type is not `image/jpeg`, `image/png` or `image/webp`. Otherwise read it; if it is above the limit, scale it and send the result as `image/jpeg`
  - `ReadAsync`: allow up to `MaxSourceSize`; give the `MemoryStream` the file size as initial capacity, so that a large photo does not reallocate repeatedly
  - new private method calling `InvokeAsync<byte[]?>(ScaleDownFunction, data, mediaType, MaxScaledLength)`; `JSException` gives `null`, `null` gives `Refused`
- `src/Tsundoku.Client/Features/Covers/CoverUploadStatus.cs`: the comment of `Refused` names "too large" as an example; adjust it to the new behavior.
- `VolumeDetailPage` needs no code change: `PrepareAndSubmitAsync` already locks the page during `UploadAsync` and sends the command after leaving.

**Further decisions**

- *Seam for tests:* `IJSRuntime`, which bUnit's `JSInterop` stubs. No additional interface.
- *Type check before scaling:* without it, the browser would also convert a large GIF, AVIF or SVG to JPEG, although the concept excludes these types and small ones are refused.
- *JPEG output:* not every browser can encode WebP in a canvas (it then silently returns PNG), and a PNG of a photo can exceed the limit again.
- *1600 pixels, quality 0.85:* the largest cover in the app is shown at 128 x 192 CSS pixels, so this leaves ample reserve. The worst case measured, 1600 x 1600 pixels of random noise, is 1.8 MB, so one pass is enough and no retry loop is needed. The server would answer an unexpected larger result with `413`, which is already `Refused`.
- *CSP:* `img-src` already allows `blob:`; no change.

### Data and migrations

_None._

### Localization and configuration

No new key and no setting. If question 1 is answered as recommended, change the value of `VolumeDetail.CoverHint` in `src/Tsundoku.Shared/Localization/`; `{0}` stays `MaxCoverMegabytes`:

- `SharedResources.resx`: `JPEG, PNG or WebP. Images above {0} MB are scaled down.`
- `SharedResources.de.resx`: `JPEG, PNG oder WebP. Bilder über {0} MB werden verkleinert.`

`VolumeDetail.CoverRefused` stays as it is, as the issue requires.

### Concept and documentation

- `docs/concept.md` 6.2, paragraph about `PUT /api/covers/{id}`: the client scales a chosen image above 5 MB down to at most 1600 pixels per edge and uploads it as JPEG; a smaller one is uploaded unchanged; files above 50 MB are refused (question 2).
- `docs/concept.md` 10, row `/volumes/{id}`: a chosen photo above the limit is scaled down before the upload.
- `docs/architecture.md`, *Covers*, bullet *Upload*: `CoverClient` reads the file into memory first and scales it with `tsundoku.covers.scaleDown`; why not `RequestImageFileAsync` (never ends for an unreadable file, needs the input element until the end).
- `docs/operations.md` stays: requests are still at most 5 MB.

### Tests

Project `tests/Tsundoku.Client.Tests`. Set the function up with `JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction, _ => true)`.

`Features/Covers/CoverClientTests` (give the private `UploadAsync` helper parameters for content and content type):

- `LargeImageIsScaledDown`, theory over the three allowed types, size `MaxImageSize + 1`: outcome `Stored`; the function received the original bytes, the declared type and `MaxScaledLength`; the only request carries the returned bytes as `image/jpeg`.
- `ImageWithinLimitIsSentUnchanged`, size exactly `MaxImageSize`: the request carries the original bytes and type; the function is not invoked.
- `UnreadableLargeImageIsRefused`, theory: the function returns `null`, or throws `JSException`; outcome `Refused`, no request.
- `UnsupportedLargeFileIsRefused`, theory `image/gif`, `image/svg+xml`, `text/plain`, empty type: `Refused`, function not invoked, no request.
- `TooLargeSourceIsRefused`, size `MaxSourceSize + 1`, type `image/jpeg`: `Refused`, function not invoked, no request.

`Features/Volumes/VolumeDetailPageTests`:

- `LargePhotoIsStoredScaledDown`: the scaled bytes are uploaded, the command refers to the uploaded ID, no problem is shown.
- `LargePhotoChosenBeforeLeavingIsAssigned`: leave the page while the scaling is pending (no result set yet), then set the result; upload and `SetVolumeCoverCommand` are sent for the original volume.
- `RefusedCoverIsNotAssigned`: the case `MaxImageSize + 1` now stands for a large file that cannot be read as an image. Set the function up to return `null` explicitly; the assertions stay.
- Assert the text of `#volume-detail-cover-hint` if it changes.

The repository has no JavaScript test setup, and adding one is beyond the issue. The implementer therefore checks the final function from `app.js` in the sandbox's Chrome (`/usr/bin/google-chrome`, Playwright under `/opt/node22/lib/node_modules`) from a scratch directory outside the repository and records the results: a JPEG above 5 MB with EXIF orientation 6 comes out upright, at most 1600 pixels per edge and below 5 MB; transparent areas become white; random bytes give `null`. A sketch of the function passed these cases, and also a 48 MP JPEG (0.8 s) and a WebP image, during planning.

### Out of scope

- Covers of series (#78) and unused covers (#74), as in the issue. #78 can use `CoverClient` as it is.
- Downscaling on the server and images within the limit, however many pixels they have.

### Open questions

1. **Should the hint below the cover button change?** It reads "JPEG, PNG or WebP, at most 5 MB." The issue only fixes the refusal message.
   - a) Change it to "JPEG, PNG or WebP. Images above 5 MB are scaled down." / "JPEG, PNG oder WebP. Bilder über 5 MB werden verkleinert." Users learn that large photos work.
   - b) Keep it. Users with a large photo are still told that it does not fit.
   - Recommendation: a.
2. **May there be an upper bound for the original file?** The issue says that images above the limit are scaled down and names no bound. The file is held in the memory of the browser, and a very large one can crash the app on a phone.
   - a) 50 MB. Larger files are refused with the existing message. The 48 MP test image has 17 MB; only unusual files, for example some 200 MP photos, could exceed the bound.
   - b) A lower bound such as 25 MB: less memory, but more photos are refused.
   - c) No practical bound: every photo is tried, at the risk of a crash of the page.
   - Recommendation: a.

### Notes

- The dependency #22 is closed; the issue has no comments.
- The existing test case `MaxImageSize + 1` expects a refusal without a request. It stays valid for unreadable files, see *Tests*.
- A truncated JPEG was decoded by Chrome as far as it goes and stored scaled down. Truncated files within the limit are accepted today as well, because the server only checks the signature.
- HEIC files stay refused, because HEIC is not one of the allowed types.
- The behavior was measured in Chrome only; Safari and Firefox are not available here.

### Revision

_N/A._

### Follow-up candidates

_None._
