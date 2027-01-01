Role: reviewer
Commit: 80d793d276b616dc8f657e19565e1a24654e366e
Verdict: pass

## Scope

Repair delta against `a220ca7`, base `origin/main` at `5c1aaf6`. The checkout is the named head, and the diff is what `06-implementer.md` describes: `barcode-scanner.js`, one comment in `app.css`, one paragraph in `docs/architecture.md`, and run files. The repair did not grow beyond its finding. The Chromium check covers the whole feature again.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 4 | note | `docs/architecture.md`, "Barcode scanner"; `barcode-scanner.js`, `getVisibleArea` | "a book the user cannot see is never scanned" is slightly too strong. The module decodes what the video area shows, also where that area is scrolled out of view. On a phone in landscape format (844×390) the area is 360 px high and only about 330 px fit below the header, so a narrow strip can be off screen. Derived from the code and the sizes, not reproduced with a barcode in that strip. | Nothing to do now. #35 may limit the height of the area when it adds its content. |

## Previous findings

- #1: `closed`. Only the visible part of the frame is decoded, see the Chromium check.
- #2 (note): `open`, accepted by the lead (`00-lead.md`). Improved by the repair: with the same dense image, blocks of the main thread fell from about 100 to 64–88 ms with the CPU throttled 4 times, and from about 155 to 104–124 ms with 6 times.
- #3 (note): `open`, accepted by the lead.

## Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 546 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 1070 passed, server 350 passed, 0 failed, 0 skipped.
- **Not run:** the integration tests, because Docker is not available; this includes `ClientHostingTests.DecoderIsServedAsWebAssembly` and the two new rows of `ContainerImageTests`. CI has to confirm them.
- The repair has no automated test. The repository has no test setup for JavaScript; the approved plan states this, and it is a follow-up candidate in `00-lead.md`. The evidence is the before/after comparison below.

### Chromium check

Client published from the reviewed head (module, stylesheet and decoder identical to the source), stubbed API, CSP read from `SecurityHeadersMiddleware`. Output: `/tmp/claude-0/s/203742588960/scratchpad/layout-reviewer-2/` (`check.log`, `mine.log`, `old/mine.log`, `shots/`, sheets `s-*.png`).

**Finding 1, own script `mine.js`.** It records every call of `OnBarcodesRead`, which closes the gap the implementer named (a hidden ISBN raised together with a visible one). Streams of 1080×1920 and 1920×1080, at 390×844, 360×640 and 1280×800, in German and English:

| Scene | Module before the repair | Reviewed head |
|---|---|---|
| Three ISBNs, only the middle one visible, portrait and landscape | all three reported | only the visible one |
| Two ISBNs, both in the cut-off part, portrait | both reported | nothing |
| Turning the phone while scanning, and back; stop and start again | hidden ones reported | only the visible one |

The decoded image also matches the screenshot of the video area: mean difference per pixel 0 to 2.3 of 255, against 2.7 to 7.4 before the repair. All 18 layout runs: no scrolling, content above the bottom navigation, no console errors.

**Whole feature, copy of the implementer's `check.js`** (only port and path of the scenes changed; its limits are in `05-reviewer.md`): `all ok`. Covers add-on, other barcodes, rotated code, release of the camera, failures and retry, no request to another origin, and offline through the service worker. Vertical scrolling is 0 in all layout lines.

**Looked at:** all 48 screenshots of `/scan` (three sizes, two languages, states idle, starting, running with light, five failures), the 18 of my own script, dark theme, offline, and the barcode scenes. Nothing is cut off, overlaps, or lies under the bottom navigation, and the texts are in the right language. In landscape format on a phone the buttons need scrolling, as accepted in the first review.

**Simulated:** the portrait and landscape streams come from a canvas, turning the phone is a change of window size and stream, and hidden page, light and `ended` event are stubbed. My two runs with a portrait file as the fake camera prove nothing for finding 1, because Chromium cropped the file to 1080×1080.

### Criteria

| Criterion | Result |
|---|---|
| Scanning works in the installed PWA on iOS and Android | Not provable here; works in Chromium with a simulated camera. Open until the maintainer checks real devices |
| Non-ISBN barcodes are ignored | Met, tested |
| English only | Met |
| Formatter, build, tests | Met; integration tests are left to CI |
| Texts in `en` and `de` | Met, tested |

The deviation from the plan (visible part instead of the whole frame) is listed and required by finding 1. The concept does not say which part is decoded, so it still agrees.

The prompt contained no intended solution or hoped-for verdict.

## Follow-up candidates

_None_ beyond the automated tests for the client's JavaScript, already in `00-lead.md`.
