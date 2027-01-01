Role: plan-reviewer
Commit: 5ba6cfc
Verdict: approve

Reviewed plan: `02-planner.md`. No blocking finding.

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | 2, "The camera also stops by itself" | A page that becomes hidden during a pending `start()` is ignored, and nothing checks again when `start()` completes. If the user switches apps while the decoder loads, the scanner can enter `Running` on a hidden page, with no further `visibilitychange` to stop it. This contradicts the planned concept sentence that the camera stops when the app goes to the background. | The plan names the exception for the permission dialog but no check after it. Derived from the plan text, not reproduced. | Before `start()` returns `Running`, check `document.visibilityState`; if it is hidden, release the camera and return `Idle`. Add the case to the Chromium check. |
| 2 | note | 2, "Loop" | The plan does not say what happens when drawing or `readBarcodes` throws while the scanner runs. The loop would end with an unhandled rejection while the UI still shows a running camera that never reads. | `readBarcodes` can throw, for example `Failed to allocate ... bytes in WASM memory` in `es/share.js`. After `start()` the module can only report `OnBarcodesRead` and `OnCameraStopped`. | Log a failed frame and continue with the next one. |
| 3 | note | 2, "Error mapping" | The mapping goes by error name only, but `play()` can also reject with `NotAllowedError` (playback refused by the browser) and `AbortError`. A refused playback would then tell the user to allow the camera, although it is allowed. | `start()` awaits both `getUserMedia` and `play()`, with one mapping for both. | Apply `PermissionDenied` only to errors of `getUserMedia`; map errors of `play()` to `CameraUnavailable` or `Failed`. |
| 4 | note | Tests, `BarcodeScannerTests` | "Starting the camera clears the debounce" (section 3) has no named test. `StoppedCameraCanBeStartedAgain` is only described with `OnCameraStopped`. | Test list of the plan. | Extend that test: the same ISBN is raised again right after a restart, without advancing the time. |
| 5 | note | Notes | The stop in the background and the tap needed afterwards are visible to users, go beyond the wording of concept 8.4, and were not asked as a question. They agree with its "camera started by a user gesture", so this does not block. | Concept 8.4; `01-planner.md` and `02-planner.md` ask nothing about it. | The lead names this behavior in the pull request, next to the manual check on real devices. |

## Previous findings

_N/A._

## Maintainer questions

_None._ The first criterion ("installed PWA on iOS and Android") can only be confirmed by the maintainer on real devices. The plan states this and leaves the criterion unticked.

## Checked

- **Coverage:** compared issue #34 (no comments) with the plan. Every scope item and criterion has a part and a named test or a stated manual check. Assignment, modes and unresolved scans belong to #35 and #37, whose text I read.
- **Dependencies:** #12 is closed.
- **Premise, repository:** read the placeholder `ScanPage`, `Isbn13.IsValid`, `UpdateNotice`, `SecurityHeadersMiddleware` (camera and `wasm-unsafe-eval` allowed), the service worker patterns, `.gitattributes`, `Common.TryAgain`, the `TimeProvider` registration, `RepositoryPaths`, and the test classes the plan extends. All are as described. The target paths are not ignored by `.gitignore` or `.dockerignore`.
- **Premise, package:** downloaded `zxing-wasm` 3.1.9. The integrity and the three SHA-256 values match, line endings are LF, the only import of `index.js` is `../share.js`, and the default address is jsDelivr. The WebAssembly hash is in `index.js`, the version and the commit are in `share.js`, as `FilesBelongToSameVersion` needs.
- **Premise, decoding:** ran the reader in Node with the planned options on generated barcodes. ISBN read at 0 and 90 degrees; with EAN-5 add-on exactly 13 digits (`'Read'` appends the add-on); ISBN next to another EAN returns both, the other one first; UPC-A is returned with a leading `0`; a wrong check digit is not read.
- **Premise, retry:** in Chromium with the script and connect rules of the CSP, a failed `.wasm` request made the next attempt fail too; after `purgeZXingModule()` it succeeded.
- **Concept:** 8.4 and the `/scan` row in section 10. No contradiction; the additions are listed as concept changes.
- **Conventions:** feature folder, no data access from the page, no model change, no new setting, texts in `en` and `de`, no inline styles. `DataAccessConventionTests` does not forbid the planned services.
- **Tests:** the component tests assert their criterion and would fail without the change. In setup mode, which both server tests run in, `SetupModeMiddleware` lets paths with a file extension through, so a missing file would not pass as `200` with the expected type. The module itself has no automated test in CI; the plan states this and covers it with the Chromium check.
- **Simplicity:** no new NuGet or build dependency, no worker, no camera selection. The choice against `BarcodeDetector` is reasoned.
- **Not checked:** behavior of real iOS and Android devices, and the .NET build and tests (nothing is implemented yet).
- **Prompt:** it contained no intended solution, suspected cause or hoped-for verdict.

## Follow-up candidates

_None_ beyond the one already in `00-lead.md` (automated tests for the client's JavaScript).
