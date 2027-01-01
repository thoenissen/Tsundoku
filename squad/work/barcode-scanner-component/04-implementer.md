Role: implementer
Commit: 6b42034
Verdict: done

Implements `02-planner.md` with notes 1 to 4 of `03-plan-reviewer.md`.

## Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/wwwroot/lib/zxing-wasm/` | `zxing-wasm` 3.1.9, reader build, unmodified, with both licenses and `NOTICE.txt`. Downloaded again; integrity and the three SHA-256 values match the plan | Scanning works |
| `src/Tsundoku.Client/wwwroot/js/barcode-scanner.js` | Camera lifecycle, error mapping, decoding loop, light | Scanning works |
| `src/Tsundoku.Client/Features/Scan/BarcodeScanner.razor(.cs)`, `BarcodeScannerState.cs`, `BarcodeScannerStart.cs` | Component: ISBN check, debounce, states | Scanning works, other barcodes are ignored |
| `src/Tsundoku.Client/Features/Scan/ScanPage.razor(.cs)` | Scanner and last scanned ISBN instead of the placeholder | Scanning works |
| `src/Tsundoku.Client/wwwroot/css/app.css` | Block `Barcode scanner`; pressed state of the light button | Scanning works |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `.de.resx` | The 11 keys of the plan | Texts in `en` and `de` |
| `docs/concept.md` 8.4, `docs/architecture.md` "Barcode scanner" | As planned | English documentation |

Notes of the plan review:

1. `start()` checks `document.visibilityState` before it returns `Running`; if hidden, it releases the camera and returns `Idle`.
2. A failed frame is logged and the loop continues.
3. `PermissionDenied` comes only from `getUserMedia`; every rejection of `play()` is `CameraUnavailable`.
4. `StoppedCameraCanBeStartedAgain` raises the same ISBN again right after the restart without advancing the clock.

## Deviations from the plan

Internal only:

- `start()` also returns `CameraUnavailable` if the track has already ended before the scanner runs, because its `ended` event would be missed.
- Additional test helper `FailingImportHandler`: the setup methods of bUnit cannot let the import of a module fail.
- Two tests beyond the plan: `StartingCameraShowsProgress`, `ReadAfterStopIsIgnored`.

The offline check of the plan was done without a cold start, see `Checks run`.

## Tests

- New: `Features/Scan/BarcodeScannerTests`, `ScanPageTests`, `VendoredDecoderTests`, `SharedResourcesTests.EveryScannerFailureHasText`.
- New, integration, **not run here**: `ClientHostingTests.DecoderIsServedAsWebAssembly`, two rows of `ContainerImageTests.ContainerServesStaticWebAsset`.
- `barcode-scanner.js` has no automated test; it is covered only by the Chromium check below.

## Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 546 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"`: client 1070 passed, server 350 passed, 0 failed. Integration tests did not run because Docker is not available.

### Chromium check

Published client (`dotnet publish`), stubbed API, CSP read from `SecurityHeadersMiddleware`, fake camera. Scripts, log and screenshots: `/tmp/claude-0/s/203742588960/scratchpad/layout-implementer/` (`server.js`, `check.js`, `check.log`, `shots/`). The last run ended with `all ok`.

**Layout** of `/scan` at 390×844, 360×640 and 1280×800, each in German and English, in the states idle, starting, running with the light on, and all five failures:

- measured: no horizontal or vertical scrolling, and all content ends above the bottom navigation in every combination (tightest: running at 360×640, 460 of 576 px);
- looked at 12 of the 55 screenshots, among them every state except three of the failure texts, both languages, all three sizes and one dark theme: video area, buttons and texts are aligned, nothing is cut off or overlaps. On desktop the video is 480 px wide and left-aligned with the heading.

**Behavior:**

- ISBN with EAN-5 add-on gives the 13 digits; another EAN-13 and a UPC-A give nothing; an ISBN next to another EAN, one rotated by 90 degrees and one at 1920×1080 are read.
- Real refusal (`=deny`) gives the permission text, no camera gives "No camera was found."; missing `mediaDevices` gives "not supported"; a refused `play()` gives "could not be started".
- All tracks end after stop, leaving while running, leaving during a pending `getUserMedia`, going to the background, and going to the background while the decoder loads. Returning does not start the camera; a tap does.
- A failed `.wasm` request and a failed module import each show the failure; "Try again" then works.
- Three frames that throw are logged, then the ISBN is read.
- No request left the origin, no console errors.
- Offline through the service worker: the running app went offline before `/scan` was opened for the first time in that page; the scanner loaded and read the ISBN.

**Simulated, not real:** the hidden page (`visibilityState` overridden), the light (capability and `applyConstraints` stubbed), the `ended` event, and the error names in the layout run.

**Not checked:** real iOS and Android devices. The first acceptance criterion stays open until the maintainer confirms it.

## Repairs

_N/A._

## Follow-up candidates

- Automated tests for the client's JavaScript (already in `00-lead.md`).

Not a candidate, only for information: a cold start or reload without a server shows "The server is not reachable." on every page including `/scan`, because `GET /api/account/me` has to answer first. This is existing behavior. #38 requires the reload in airplane mode.

The prompt contained no intended solution.
