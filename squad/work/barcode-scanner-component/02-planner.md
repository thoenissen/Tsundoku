Role: planner
Commit: 060c9a8
Verdict: plan ready

## Goal

A user can scan the barcode of a book with the phone camera inside the app. A reusable component starts the camera after a tap, reads continuously, ignores everything that is not an ISBN, and hands every scanned ISBN to the page that embeds it. If the camera cannot be used, the component says why and what to do. Changing data with a scanned ISBN is not part of this issue (#35, #36, #37).

`/scan` shows the scanner and the last scanned ISBN.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Scanning works in the installed PWA on iOS and Android | `BarcodeScanner` with `js/barcode-scanner.js` and the vendored decoder; `/scan` embeds it; the decoder files are precached by the existing service worker patterns (`/\.wasm/`, `/\.js$/`) | `BarcodeScannerTests` (component), `ContainerImageTests` and `ClientHostingTests` (delivery), Chromium check with a fake camera. **Real devices cannot be tested in the sandbox or in CI**: the maintainer has to confirm this criterion, see `Notes` |
| Non-ISBN barcodes are ignored | Decoder limited to EAN-13; every text is checked with the existing `Isbn13.IsValid` | `BarcodeScannerTests.OtherBarcodeIsIgnored` |
| Code, comments and documentation are in English | All parts; only `SharedResources.de.resx` is German | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | `Tests` section | CI |
| All new UI texts exist in `en` and `de` | `Localization and configuration` | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages`, new `EveryScannerFailureHasText` |

Scope items without a criterion of their own: add-on codes (decoder option, Chromium check), debounce, torch, missing permission (`BarcodeScannerTests`).

## Approach

### 1. Vendored decoder: `src/Tsundoku.Client/wwwroot/lib/zxing-wasm/`

`zxing-wasm` 3.1.9 (npm, built from `zxing-cpp` commit `16f1d281f280700abb73ea14b16f6af197a98a09`). Source: `https://registry.npmjs.org/zxing-wasm/-/zxing-wasm-3.1.9.tgz`; the download matched the registry integrity `sha512-JcAPYEebzxAg739eg3d3x9CQEFFDL/kjeFExjAT976w2ULqdOz5spxSZhi+QC/Ge8vF6Q8jGHhNsjGtoNSeu/Q==`. Check it again when vendoring. Copy unmodified and keep the relative layout, because `index.js` imports `../share.js`:

| Target | Source in the package | SHA-256 |
|---|---|---|
| `es/reader/index.js` (45 KB) | `dist/es/reader/index.js` | `c22e2ef77f107112c4859cd08eeaa00a8df755dbc5c18ce09822372dd6a5f103` |
| `es/share.js` (18 KB) | `dist/es/share.js` | `3fda73084acfcc32c2c8f70553744b9445735f5187b60332ea256a462a148824` |
| `reader/zxing_reader.wasm` (959 KB) | `dist/reader/zxing_reader.wasm` | `98354cd653ca45dd875673c34ab4b0e995672f3eda758d6ab79a1ed8b77811f1` |
| `LICENSE.txt` | `LICENSE` (MIT) | |
| `LICENSE.zxing-cpp.txt` | Apache-2.0 text, `https://raw.githubusercontent.com/zxing-cpp/zxing-cpp/master/LICENSE` (that repository has no `NOTICE`) | |
| `NOTICE.txt` | own file: name, version, source, `zxing-cpp` commit, both licenses, "files are unmodified" | |

- Reader build only; the full and writer builds are not needed.
- The ES build rather than the IIFE one: it can be imported by our module without a global, and it is not minified.
- By default the library loads its `.wasm` from the jsDelivr CDN, which the CSP (`connect-src 'self'`) blocks. `locateFile` must therefore always be overridden.

### 2. JavaScript module: `src/Tsundoku.Client/wwwroot/js/barcode-scanner.js`

An ES module loaded with `import()` only when the component is used, so the start of the app does not load about 1 MB more. This is why it is not added to `app.js`. It contains no UI text and no rule about ISBNs.

`createScanner(video, reference)` returns an object with:

- `start()` → `{ state, hasTorch }`, where `state` is a name of `BarcodeScannerState`
  - Calls `getUserMedia` first, directly within the user gesture: `video: { facingMode: 'environment', width: { ideal: 1920 }, height: { ideal: 1080 } }`, no audio. A plain `facingMode` is a preference, so a desktop webcam works too. Loads the decoder in parallel with `prepareZXingModule({ overrides: { locateFile }, fireImmediately: true })`; the address is built from `import.meta.url`. A rejected decoder promise must also be handled when the camera fails.
  - The `overrides` object is one constant of the module: the library compares it by reference of its members, and a new `locateFile` function per call would create a new decoder instance every time.
  - If the decoder fails to load, call `purgeZXingModule()`. The library keeps the rejected promise, so without this every later attempt fails at once, even with a working connection (reproduced in Chromium; after the purge the next attempt succeeded).
  - Sets `video.muted = true` and `video.playsInline = true` as properties as well, because Blazor only sets the attributes and `setAttribute('muted')` does not mute. Then sets `srcObject` and awaits `play()`.
  - Reads `track.getCapabilities?.().torch` only after `play()`, because Chrome on Android fills it in late.
  - Error mapping: no `navigator.mediaDevices?.getUserMedia` → `NotSupported`; `NotAllowedError` → `PermissionDenied`; `NotFoundError`, `OverconstrainedError` → `CameraNotFound`; `NotReadableError`, `AbortError` → `CameraUnavailable`; `NotSupportedError` → `NotSupported`; anything else, including a decoder that does not load → `Failed`. Every failure releases the tracks.
- `stop()`: ends the loop, stops all tracks, clears `srcObject`, removes the listeners. Callable at any time, repeatedly, and during a pending `start()`: after every `await`, `start()` checks whether it was stopped, releases the camera and returns `Idle`. Otherwise the camera stays on when the user leaves the page during the permission prompt.
- `setTorch(isOn)` → `bool`: `applyConstraints({ advanced: [{ torch: isOn }] })`; `false` if it is rejected.

Loop: draw the current frame on a reused canvas (`willReadFrequently: true`), `readBarcodes(imageData, { formats: ['EAN13'], eanAddOnSymbol: 'Ignore', tryHarder: true, tryRotate: true })`, report all texts of the frame with `reference.invokeMethodAsync('OnBarcodesRead', texts)` if there are any, wait 100 ms, repeat. Frames are skipped while `video.readyState` is below `HAVE_CURRENT_DATA`. The loop does not wait for the .NET call, so a slow handler of the page does not stop the scanning; a rejected call is written with `console.error` unless the scanner was stopped.

- All results of a frame are reported, not only the first: a frame with an ISBN and another EAN returned both, with the other one first.
- The decoder runs on the main thread. Measured in the sandbox: 7 to 10 ms per frame at 1280×720 and 1920×1080 with `tryHarder`. Even a phone several times slower stays responsive with the pause, so a worker is not worth its complexity.

The camera also stops by itself, which the module reports with `OnCameraStopped`: when the track raises `ended`, and when the page becomes hidden (`visibilitychange`) while the scanner runs. During a pending `start()` a hidden page is ignored, because a permission dialog can hide it. The user starts the camera again with a tap.

**Why a tap, both at first and after a return:** opening `/scan` must not trigger a permission prompt without context or switch on a camera and its battery use unasked, and a phone taken out of the pocket must not start filming by itself. A start without a tap also depends on iOS behavior (repeated prompts, playback without a gesture) that cannot be tested here. The cost is one tap per visit. Starting automatically can be added later without changing the module, see `Notes`.

### 3. Component: `src/Tsundoku.Client/Features/Scan/`

- `BarcodeScannerState.cs`: enum `Idle`, `Starting`, `Running`, `PermissionDenied`, `CameraNotFound`, `CameraUnavailable`, `NotSupported`, `Failed`, with `JsonStringEnumConverter` like the other enums that cross JSON.
- `BarcodeScannerStart.cs`: record with `State` and `HasTorch`, the result of `start()`.
- `BarcodeScanner.razor` / `.razor.cs`, `IAsyncDisposable`:
  - Parameter: `[EditorRequired] EventCallback<string> OnIsbnScanned`, raised with the 13 digits.
  - Injects `IJSRuntime` and `TimeProvider`. Constants for the module path and function names are public, as in `UpdateNotice`, so the tests can use them.
  - Imports the module and creates the scanner after the first rendering, so that the tap only has to call `start()`. If the import fails, the state stays `Idle` and the next tap repeats the import; if that fails too, the state is `Failed`. Chromium loads the module again after a failed import; other browsers may remember the failure, which is why the text also suggests reloading the app.
  - `[JSInvokable] OnBarcodesRead(string[] texts)`: skips texts for which `Isbn13.IsValid` is `false`, applies the debounce, raises the event. Ignored unless the state is `Running`.
  - `[JSInvokable] OnCameraStopped()`: back to `Idle`.
  - `DisposeAsync`: `stop()`, then disposes the JavaScript references and the `DotNetObjectReference`; `JSException` is ignored as in `UpdateNotice`. If the import is still pending, its result is disposed afterwards.
- **Debounce:** an ISBN is raised when it is read for the first time, and again only after it has not been read for 2 seconds. Every read extends this time, so holding the camera on a book raises it once, however long. The time is kept per ISBN, because with two books in the frame a single "last ISBN" would raise both alternately. Starting the camera clears it. It is in C# so that it can be tested with `FakeTimeProvider`.
- **States in the UI:**
  - `Idle`: hint and primary button "Start camera".
  - `Starting`: video area with `LoadingIndicator`; no start button, so a second tap does nothing.
  - `Running`: video (`playsinline`, `muted`, `aria-label`), button "Stop camera", and, with torch support, a button "Light" with `aria-pressed`. It only changes its state if `setTorch` returned `true`.
  - Failures: text of the state with `role="alert"` and the button `Common.TryAgain`, which starts again.
  - The `<video>` element is always rendered and its area hidden with the `hidden` attribute, because its reference is passed to JavaScript once. It is visible from `Starting` on, because iOS does not reliably play a hidden video.
- `ControlLock` is not used: it protects changes, and these buttons change no data.
- No online check: the scanner works offline.

### 4. `/scan`: `Features/Scan/ScanPage.razor`, new `ScanPage.razor.cs`

Replaces the placeholder: title and heading as before, `<BarcodeScanner>`, and below it a live region (`role="status"`) with the last scanned ISBN (`Scan.LastIsbn`), rendered from the start so that screen readers announce the change. #35 replaces this output with the modes. The page uses no collection data.

### 5. Styles: `wwwroot/css/app.css`

Block `.barcode-scanner`: video area over the full width with at most `30rem`, `aspect-ratio: 4 / 3`, `object-fit: cover`, `--radius`, dark background; buttons in a wrapping row. No inline styles (CSP). Make sure that a `display` rule does not override `hidden`. The page must be usable without scrolling on a phone in portrait format, and the fixed bottom navigation must not cover the buttons.

### No change needed

The server already allows everything: `Permissions-Policy: camera=(self)` and `'wasm-unsafe-eval'` in `SecurityHeadersMiddleware`. The decoder was loaded and run in Chromium under exactly this CSP. The patterns of `service-worker.published.js` cover all files needed at runtime. `.gitattributes` treats `*.wasm` as binary; the two vendored `.js` files have LF line endings, so their hashes survive a checkout.

## Data and migrations

_None._

## Localization and configuration

New keys in `SharedResources.resx` and `SharedResources.de.resx` (German uses "du"); `Common.TryAgain` is reused. No new settings.

| Key | en | de |
|---|---|---|
| `Scanner.Hint` | Point the camera at the barcode on the back of the book. | Richte die Kamera auf den Barcode auf der Rückseite des Buchs. |
| `Scanner.Start` | Start camera | Kamera starten |
| `Scanner.Stop` | Stop camera | Kamera stoppen |
| `Scanner.Torch` | Light | Licht |
| `Scanner.Video` | Camera image | Kamerabild |
| `Scanner.Error.PermissionDenied` | Tsundoku is not allowed to use the camera. Allow the camera for this app in the settings of your device or browser, then try again. | Tsundoku darf die Kamera nicht verwenden. Erlaube die Kamera für diese App in den Einstellungen deines Geräts oder Browsers und versuche es dann erneut. |
| `Scanner.Error.CameraNotFound` | No camera was found. | Es wurde keine Kamera gefunden. |
| `Scanner.Error.CameraUnavailable` | The camera could not be started. Close other apps that use it, then try again. | Die Kamera konnte nicht gestartet werden. Schließe andere Apps, die sie verwenden, und versuche es dann erneut. |
| `Scanner.Error.NotSupported` | This browser does not support the camera in this app. | Dieser Browser unterstützt die Kamera in dieser App nicht. |
| `Scanner.Error.Failed` | The scanner could not be loaded. Try again or reload the app. | Der Scanner konnte nicht geladen werden. Versuche es erneut oder lade die App neu. |
| `Scan.LastIsbn` | Scanned ISBN: {0} | Gescannte ISBN: {0} |

## Concept and documentation

- `docs/concept.md` 8.4, extended: the vendored package is `zxing-wasm` and loads only when the scanner is used; repeated reads of an ISBN count once until it has not been read for 2 seconds; light button where the device supports it; the camera stops when the app goes to the background and is started again with a tap; a message explains a missing permission or camera. The `/scan` row in section 10 describes the final state and stays as it is.
- `docs/architecture.md`, new section "Barcode scanner" after "Client data layer": the split between module (camera, decoding) and component (ISBN check, debounce, UI), how a page embeds the component, and how to update the vendored files (download, check the integrity, replace all files of one version together, update `NOTICE.txt`; Dependabot does not cover them).

## Tests

`tests/Tsundoku.Client.Tests`:

- `Features/Scan/BarcodeScannerTests` (`ClientTestContext`, `JSInterop.SetupModule`, `FakeTimeProvider`)
  - `CameraStartsAfterTap`: `start` is not called by rendering, only by the button; then the video and the stop button are shown.
  - `IsbnIsRaised`: one valid ISBN raises the event with its digits.
  - `OtherBarcodeIsIgnored` (theory): `4006381333931`, `0012345678905` (UPC-A as EAN-13), `9783551790018` (wrong check digit), `978355179001950999` (ISBN with add-on digits).
  - `IsbnNextToOtherBarcodeIsRaised`: both texts in one call raise only the ISBN.
  - `RepeatedReadIsRaisedOnce`: reads every second for 5 seconds raise one event.
  - `IsbnIsRaisedAgainAfterPause`: read again after more than 2 seconds without a read.
  - `AlternatingIsbnsAreRaisedOnceEach`.
  - `FailureShowsReasonAndRetry` (theory over the five failures): text with `role="alert"`; the button calls `start` again.
  - `ModuleThatCannotBeLoadedShowsFailure`: `import` throws `JSException`.
  - `TorchButtonIsOnlyShownWithSupport`, `TorchIsSwitched`, `RejectedTorchStaysOff`.
  - `StopButtonStopsCamera`, `StoppedCameraCanBeStartedAgain` (`OnCameraStopped`), `LeavingPageStopsCamera` (dispose).
- `Features/Scan/ScanPageTests.ScannedIsbnIsShown`. The existing `PageTests` keeps checking route, heading and title of `ScanPage`.
- `Features/Scan/VendoredDecoderTests` (reads files through `RepositoryPaths.ClientSourceDirectory`)
  - `FilesBelongToSameVersion`: the SHA-256 of `zxing_reader.wasm` appears in `es/reader/index.js` (the library exports it as `ZXING_WASM_SHA256`), and the version and the `zxing-cpp` commit in `NOTICE.txt` appear in `es/share.js`. Catches an incomplete update.
  - `LicensesAreIncluded`: both license files exist and name MIT and Apache License 2.0.
- `Localization/SharedResourcesTests.EveryScannerFailureHasText`: every failure state has a `Scanner.Error.*` text, like the existing tests for enums.

`tests/Tsundoku.Server.Tests` (integration, CI only):

- `Hosting/ClientHostingTests.DecoderIsServedAsWebAssembly`: `/lib/zxing-wasm/reader/zxing_reader.wasm` answers `200` with `application/wasm`.
- `Deployment/ContainerImageTests.ContainerServesStaticWebAsset`: additional rows for `/js/barcode-scanner.js` and `/lib/zxing-wasm/reader/zxing_reader.wasm`.

Chromium check by implementer and reviewer, outside the repository (the maintainer's instruction in `00-lead.md`, plus the JavaScript, which has no automated tests). Use the **published** client with a stubbed API and the CSP of `SecurityHeadersMiddleware`, otherwise neither the service worker nor the policy is tested:

- `/scan` at phone and desktop width, in `de` and `en`: start, running, every failure text.
- Fake camera: `--use-fake-ui-for-media-stream --use-fake-device-for-media-stream --use-file-for-fake-video-capture=<file>.mjpeg`. Videos with an ISBN plus EAN-5 add-on (shows the 13 digits), another EAN-13 (shows nothing), and a barcode rotated by 90 degrees (is read).
- Refusal: `--use-fake-ui-for-media-stream=deny` gives `NotAllowedError`; no fake device gives `NotFoundError`. `--deny-permission-prompts` gives `NotSupportedError` in headless mode and is not usable for this.
- Leaving the page while running and during a pending `getUserMedia` ends all tracks.
- The `.wasm` request fails once (route it to an error), then succeeds: the failure text appears, and "Try again" starts the scanner.
- No request leaves the origin; after the service worker is installed, scanning also works with the network switched off.

## Out of scope

- Everything that happens with a scanned ISBN: Receive / Check toggle, vibration, sound and cover (#35), check result (#36), assignment, unresolved scans and the scan button on the volume page (#37).
- Choosing between several cameras, zoom, and typing an ISBN by hand: not in the issue.
- Reading ISBN-10 or codes other than EAN-13.

## Open questions

_None._

## Notes

- **The first criterion needs a check by the maintainer** on an iPhone with the installed PWA and on an Android phone. Chromium with a fake camera proves decoding, policy and offline delivery, but not the camera behavior of iOS. The pull request should say so and leave this criterion unticked. To check: start, permission prompt, refusal and later permission, scanning a book with a price add-on, light, switching to another app and back.
- The camera needs HTTPS (or `localhost`); `docs/operations.md` already requires TLS at the proxy.
- Prototype results (Chromium, sandbox scratch directory, not committed), with `formats: ['EAN13']`: ISBN read at 0, 4 and 90 degrees, not at 35 degrees with small bars. With `eanAddOnSymbol: 'Ignore'` an ISBN with EAN-5 returns exactly the 13 digits; with `'Read'` the add-on digits are appended. UPC-A is reported as EAN-13 with a leading `0`, which the prefix check excludes.
- CodeQL also analyzes the vendored `.js` files. If it reports something there, exclude `wwwroot/lib` in `codeql.yml` and do not change the files. Not planned in advance.
- The start with a tap is the one place where a different solution would be visible to users. If the check on real devices shows that the extra tap is annoying, starting automatically when the permission is already granted is the alternative. #37 should also consider it: there the user has already tapped "scan" before the component appears.
- The prompts and `00-lead.md` contained no intended solution. The maintainer's answers were taken from `00-lead.md`.

## Revision

Answers of the maintainer in `00-lead.md`, compared with `01-planner.md`:

- **Question 1, option A:** `/scan` shows the scanner and the last scanned ISBN, as planned in section 4. The alternative is removed.
- **Question 2, option A:** `zxing-wasm` 3.1.9 is vendored, as planned in section 1. The alternative is removed.
- **The concept is not law:** every part that follows the concept was checked for a reason of its own. **No part remains that was chosen only because the concept prescribes it, and the plan does not deviate from it.** One part of `01-planner.md` did rest on the concept: the tap after the app returns from the background was justified mainly with "concept 8.4 requires a gesture". It now has its own reasons (section 2) and stays.

| Prescribed by the concept | Alternative considered | Result |
|---|---|---|
| ZXing as WebAssembly (also in the issue) | The browser's `BarcodeDetector` | Safari on iOS does not offer it by default, so ZXing would be needed anyway; two decoders would behave differently per device and double the tests. Keep |
| Vendored, no npm build | CDN, or an npm build step | The CSP blocks a CDN and the scanner must work offline; an npm build would add a toolchain for three files. Keep |
| EAN-13 with 978/979 only, add-ons ignored (also in the issue) | Accept more codes | `Volume.Isbn` stores exactly this format, and the add-on is a price. Keep |
| Rear camera, `playsinline` | None | Technically necessary: the barcode is in front of the phone, and without `playsinline` iOS opens the video in full screen. Keep |
| Camera started by a gesture | Start when the page opens or becomes visible again | Saves a tap, but see the reasons in section 2. Keep |

Changed beyond the answers: the decoder is purged after a failed load and its `overrides` object is a constant (section 2), because "Try again" would otherwise never have worked after a failed download. The Chromium check covers this.

## Follow-up candidates

- **Automated tests for the client's JavaScript** (already recorded in `00-lead.md`, undecided). `js/app.js` and the new `js/barcode-scanner.js` (camera lifecycle, error mapping, decoder options) have no tests in CI, because the repository has no JavaScript or browser test setup. A small Playwright or `node --test` job could cover them, including decoding a stored barcode image after an update of the vendored decoder. This introduces a new test tool, so it is not part of this plan.
