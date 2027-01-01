Role: reviewer
Commit: 89eb66ecd7e6a005b468bd6b74c26be19dab7509
Verdict: #37: pass; #123: pass

## #37

### Scope
Repair delta `5c19460..89eb66e` and what it reaches, on top of the full review in `07-reviewer.md`. The checkout is the named SHA, and the diff is what `08-implementer.md` describes. The repair did not grow beyond its findings.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 24 | note | `IsbnAssignment.IsRejected` | One rare case of finding 19 is left. Input: 390x740, tap "Zuordnen und empfangen", the server rejects with `DuplicateIsbn`, and the pull directly after this answer fails. The client does not know the other volume, so the form returns instead of its view, and "Ein anderer Band hat bereits diese ISBN." lies at 8 to 32 px behind the app bar. The next successful pull shows the volume. It needs a connection that breaks between two consecutive requests, so it does not block. | Treat `DuplicateIsbn` like `AssignmentRejected` while the form is shown. |

### Previous findings
- 18 `closed`: in Chromium, Enter in the search field sends nothing but the `CreateUnresolvedScan` of the scan, and the search stays. Enter in the number field still submits.
- 19 `closed`: the reason is below the button, has the focus and is completely visible between the app bar and the navigation in all sizes checked below. For the remaining rare case see 24.
- 20 `closed`: the entry says that the scan could not be removed. After the connection returned, a second attempt removes the entry.
- 21 `closed`: text and buttons stay unchanged during the request.
- 22 `closed`: the text is gone from the list and the view of the owner.
- 23 `closed`: the text names the edition in `en` and `de`.

### Checks run
- Tests: with the repairs 18 to 22 reverted in a copy of the tree, `SearchDoesNotSubmitForm`, `RejectedAssignmentKeepsScan`, `FailedRemovalIsReported`, `FailedResolutionKeepsScans` (both cases), `ScannedIsbnStaysWhileSaving`, `ListedScanIsDismissed` and `ScanOfReceivedVolumeIsRemoved` fail. No test was weakened; the changed expectations follow the findings.
- The two deviations from the plan are listed and justified. Concept 10 (`/scan`) and `architecture.md` describe the new behavior.

Layout: client published from a `git archive` of the head SHA, Chromium, stubbed API, German and English. No overflow, no console errors.
- The implementer's scripts were read and run again: `repair.js` 80 of 80 rejected assignments visible and focused, 0 problems; `check.js` with the 25 earlier states at 360x740 and 1280x800, 0 problems.
- Own states with screenshots of the visible part: rejected assignment at 320x568, 390x420, 390x740 in the dark theme, 740x360 and 800x600; Enter in the search field followed by the choice of the light novel; a rejected scan in the list and opened again; `DuplicateIsbn` with a failed pull; failed and repeated removal; a running save with another book scanned meanwhile, at 390x740 and 1280x800.
- I looked at 35 screenshots, covering every repaired state at phone and desktop width; the rest was only checked by the scripts. Seven of the 35 are full-page ones of unrepaired states.

Files: `/tmp/claude-0/s/605710742793/scratchpad/layout-review-2` (`own.js` with `shots`, `repair.js` with `shots-repair`, `check.js`).

Not verified: a real device with its on-screen keyboard, Safari, a screen reader.

### Follow-up candidates
_None_ beyond those in `00-lead.md`.

## #123

### Scope
The repair changes nothing that belongs to #123; the verdict of `07-reviewer.md` stands.

### Findings
_None._

### Previous findings
_N/A._

### Checks run
The final checks below.

### Follow-up candidates
_None_ beyond the one in `00-lead.md`.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 640 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 493 passed, client 1281 passed, 0 failed.
- Not run: the integration tests, because Docker is not available. The repair changes no server code, and the previous review ran them against PostgreSQL 16. CI runs them.

The prompt contained no intended solution or hoped-for verdict.
