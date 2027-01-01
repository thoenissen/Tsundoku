Role: reviewer
Commit: a220ca7f5af54de8ca6806b474c8b1ae8abfa687
Verdict: findings

## Scope

Full review of `a220ca7` against `origin/main` (`git diff origin/main...HEAD`). The checkout is the named head, and the diff is what `04-implementer.md` describes.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `src/Tsundoku.Client/wwwroot/js/barcode-scanner.js`, `readFrame`; `src/Tsundoku.Client/wwwroot/css/app.css`, `.barcode-scanner__video` | The scanner raises ISBNs the user cannot see. The video area is 4:3 with `object-fit: cover`, but `readFrame` decodes the whole frame. An upright phone delivers a portrait frame, for example 1080×1920, of which only the middle 1080×810 (42 %) is shown. Reproduced: a 1080×1920 stream with the only barcode at y = 150 to 300 shows an empty camera image, yet `/scan` shows "Scanned ISBN: 9783770457007". With books next to each other, a book outside the image is raised as well. The next consumer, #35, marks the volume of every raised ISBN as received without asking. The Chromium check of the implementer missed it because its streams are landscape and every barcode lies in the visible part. | Decode only the visible part: derive the source rectangle of `drawImage` from `videoWidth`/`videoHeight` and the displayed size of the video, and size the canvas to it. This also halves the decoding work on an upright phone. Showing the whole frame would also fix it, but makes the area much taller. Add to the Chromium check: a portrait stream with a barcode outside the visible part gives nothing, one inside is read. |
| 2 | note | `barcode-scanner.js`, `scan`; `docs/architecture.md`, "Barcode scanner" | The decoding time of 7 to 10 ms in the plan was measured on simple images. With a dense 1920×1080 image and the CPU throttled 4 times, each frame blocks the main thread for about 100 ms, with 6 times for about 155 ms (none above 50 ms unthrottled). Together with the 100 ms pause, the UI is blocked about half of the time on a slow phone. Taps still work. | The suggestion of #1 reduces it. Include the responsiveness in the check on real devices; no other change needed now. |
| 3 | note | `BarcodeScanner.razor`, state `Starting` | There is no way to cancel while the camera starts. If the permission prompt stays unanswered or the decoder downloads slowly, the camera may already be on and the user can only leave the page. Leaving does release the camera (checked). | Show "Stop camera" during `Starting` too; `stop()` already supports it. Optional. |

## Previous findings

_N/A._

## Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 546 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 1070 passed, server 350 passed, 0 failed, 0 skipped.
- **Not run:** the integration tests, because Docker is not available. This includes the new `ClientHostingTests.DecoderIsServedAsWebAssembly` and the two new rows of `ContainerImageTests`. I only read them.

**Effectiveness of the tests.** I changed the component in a copy outside the repository and ran the scan tests. Each change made the expected test fail:

| Removed from the component | Failing tests |
|---|---|
| ISBN check | `OtherBarcodeIsIgnored` (4 rows), `IsbnNextToOtherBarcodeIsRaised` |
| Every read extends the pause | `RepeatedReadIsRaisedOnce`, `AlternatingIsbnsAreRaisedOnceEach` |
| Start clears the debounce | `StoppedCameraCanBeStartedAgain` |
| Stop on dispose | `LeavingPageStopsCamera` |
| Check of the state before raising | `ReadAfterStopIsIgnored` |
| Loading again after a failure | `ModuleThatCannotBeLoadedShowsFailure` |

**Vendored files.** Downloaded `zxing-wasm` 3.1.9 again: the integrity matches the registry, and the two scripts, the WebAssembly and the MIT license are byte-identical to the package. The Apache license is identical to the one in the `zxing-cpp` repository.

### Chromium check

Client published from the reviewed head, stubbed API, CSP read from `SecurityHeadersMiddleware`. Output: `/tmp/claude-0/s/203742588960/scratchpad/layout-reviewer/` (`check.log`, `shots/`, sheets `s-*.png`, own scripts `extra.js` and `outside.js`).

I read the implementer's `check.js` and ran a copy; only the port and the path of the scenes were changed. It tests what the handover claims, with two limits: vertical scrolling is printed but not asserted (I checked the values: 0 in all 48 layout lines), and one line, "torch button hidden without support", is always `ok`; the real check of this follows later in the script. Result: `all ok`.

- **Layout:** looked at all 48 screenshots of `/scan`: 390×844, 360×640 and 1280×800, German and English, in the states idle, running with the light on, starting, and all five failures; also one dark theme and the offline run. Nothing is cut off, overlaps, or lies under the bottom navigation; texts are in the right language. In a phone in landscape format (844×390, measured only) the buttons need a little scrolling, which is acceptable.
- **Behavior:** confirmed the results listed in `04-implementer.md`: add-on, other barcodes, rotation, release of the camera, failures and retry, offline through the service worker, no request to another origin.
- **Own additions:** portrait stream (finding 1) and dense image with a throttled CPU (finding 2).
- **Simulated:** hidden page, light, `ended` event, error names in the layout run, and the portrait stream, which is a canvas stream in place of the camera.

### Criteria

| Criterion | Result |
|---|---|
| Scanning works in the installed PWA on iOS and Android | Not provable here; works in Chromium with a simulated camera, except finding 1. Open until the maintainer checks real devices |
| Non-ISBN barcodes are ignored | Met, tested |
| English only | Met |
| Formatter, build, tests | Met; integration tests are left to CI |
| Texts in `en` and `de` | Met, tested |

The plan is followed, including notes 1 to 4 of the plan review, and the listed deviations are justified. The concept and `docs/architecture.md` agree with the change. No `TODO`, issue number, or leftover code.

The prompt contained no intended solution or hoped-for verdict.

## Follow-up candidates

_None_ beyond the automated tests for the client's JavaScript, already in `00-lead.md`. Finding 1 lies in that untested module.
