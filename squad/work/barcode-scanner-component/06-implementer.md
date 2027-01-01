Role: implementer
Commit: 34d0f8e
Verdict: done

Repair round 1: finding 1 of `05-reviewer.md`. Notes 2 and 3 are not part of it (`00-lead.md`).

## Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/wwwroot/js/barcode-scanner.js` | New `getVisibleArea`; `readFrame` draws and decodes only the part of the frame that `object-fit: cover` shows | Scanning works |
| `src/Tsundoku.Client/wwwroot/css/app.css` | Comment: the module depends on `cover` | Scanning works |
| `docs/architecture.md`, "Barcode scanner" | States that only the visible part is decoded | English documentation |

## Deviations from the plan

The plan decodes the whole frame (section 2, "Loop"). The module now decodes only the visible part, as the finding requires. The layout is unchanged.

## Tests

No automated test was added: the change lies in the JavaScript module, for which the repository has no test setup (follow-up candidate in `00-lead.md`). The reproduction is the script `visible.js`, run against the client published before the fix and after it.

## Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 546 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 1070 passed, server 350 passed, 0 failed. Integration tests did not run because Docker is not available.

### Chromium check

Client published again from the repaired code, stubbed API, CSP of `SecurityHeadersMiddleware`. Output: `/tmp/claude-0/s/203742588960/scratchpad/layout-implementer/`.

**Portrait and landscape streams** (`visible.js`, `visible-before.log`, `visible.log`, `shots/vis-*.png`): streams of 1080×1920 and 1920×1080, each with five scenes, at 390×844, 360×640 and 1280×800, in German and English, 60 runs.

| Scene | Before | After |
|---|---|---|
| ISBN in the middle; ISBN just inside the visible edge | read | read |
| ISBN only in the cut-off part: top and bottom (portrait), left and right (landscape) | **read**, 24 runs failed | nothing |
| One ISBN in the cut-off part and one in the middle | visible one shown | visible one shown |

- After the fix all 60 runs pass. The decoded size on the desktop is 1080×810 instead of 1080×1920, and 1440×1080 instead of 1920×1080.
- The last row does not prove the fix: the page shows only the last ISBN, so a hidden one raised in the same call would not be noticed. The rows above it do.
- Layout in all 60 runs: no horizontal or vertical scrolling, the result ends above the bottom navigation, no console errors. Looked at 7 of these 60 screenshots, covering both stream formats, all three sizes and both languages: the image shows what the result says, and nothing is cut off or overlaps.

**Previous check repeated** (`check.js`, `check-round1.log`): `all ok`, including the 48 layout measurements in German and English, other barcodes, rotation, failures and retry, release of the camera, and offline through the service worker. Its screenshots were taken again but not looked at again.

**Simulated:** the portrait and landscape streams come from a canvas instead of a camera. Not checked: rotating the phone while the scanner runs, and real devices.

## Repairs

- Finding 1: **fixed**. `getVisibleArea` derives the source rectangle from the size of the frame and the displayed size of the video, on every frame.

## Follow-up candidates

_None_ beyond the one in `00-lead.md`.
