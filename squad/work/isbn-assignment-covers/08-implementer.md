Role: implementer
Commit: 10e53b8687746316cc8154b5004eeee0aaaef284
Verdict: done

Repair round 1, findings 18 to 23 of `07-reviewer.md`. All belong to #37; nothing changed for #123.

## Changes
| File | What changed | Finding |
|---|---|---|
| `Features/Scan/IsbnAssignment.razor(.cs)`, `app.css` | Search outside of the form; reason of a rejected assignment below the form, with focus | 18, 19 |
| `Features/Scan/ReceiveResultCard.razor(.cs)` | No longer shows the reason of a rejected assignment; no "stored" text once a volume has the ISBN | 19, 22 |
| `UnresolvedScanQueue`, `UnresolvedScanProblem.ResolveFailed`, `UnresolvedScanText` | A failed resolution is reported | 20 |
| `Features/Volumes/ScanIsbnForm.razor(.cs)`, `VolumeDetailPage.razor` | New parameter `IsSaving`, during which the form stays as it is | 21 |
| `UnresolvedScanList.razor` | No "stored" text | 22 |
| `SharedResources.resx`, `SharedResources.de.resx` | New `Scan.ResolveFailed`, changed `IsbnAssignment.NoMatches` | 20, 23 |
| `docs/concept.md` (row `/scan`), `docs/architecture.md` (Unresolved scans) | Describe the new behavior | 18 to 20, 22 |

## Deviations from the plan
- The plan shows the reason of a rejected assignment above the form. It is now below the button of the form, as finding 19 suggests.
- The plan shows the state text of every entry in the list. "Stored" is now left out there, as finding 22 suggests.

## Tests
Written first. The ten cases below failed before the repair.
- New: `SearchDoesNotSubmitForm`, `SeriesWithoutEditionIsExplained`, `FailedRemovalIsReported`, `ScannedIsbnStaysWhileSaving`.
- Extended: `RejectedAssignmentKeepsScan` (reason at the form, focus), `RescanDuringAssignmentChangesNothing` (rejected case), `ListedScanIsDismissed`, `ScanOfReceivedVolumeIsRemoved`. `UnansweredResolutionKeepsScans` became `FailedResolutionKeepsScans` with the cases unanswered and rejected.
- `ScanMadeOfflineIsResolvedLater` expected the "stored" text in the list. It now expects the state `Stored` in the overview and no hint in the list.
- bUnit cannot show the implicit submission of a browser, so `SearchDoesNotSubmitForm` asserts the structure. The behavior was checked in Chromium.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 640 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 493 passed, client 1281 passed, 0 failed.
- Not run: the integration tests, because Docker is not available. The repair changes no server code. CI runs them.

Layout: published client, Chromium, stubbed API, German and English, screenshots of the visible part only. No horizontal overflow, no console errors.
- Rejected assignment at 390x640, 390x740, 390x780, 360x740 and 1280x800: existing and new volume, with and without a delayed answer, with lists below the form, and rejected twice in a row. In all 80 cases the reason was completely visible, not covered by the app bar or the navigation, and had the focus.
- At 360x740 and 1280x800: Enter in the search field sends only `CreateUnresolvedScan` and keeps the search; Enter in the number field still submits; failed removal; running and rejected save on the volume page; list; series without an edition.
- The 25 states of the previous check were run again at both widths and in both languages: 0 problems.
- I looked at 16 of the screenshots, covering every repaired state; the rest was only checked by the script.

Files: `/tmp/claude-0/s/605710742793/scratchpad/layout-repair` (`repair.js` with `shots-repair`, `check.js` with `shots`).

Not verified: a real device, its on-screen keyboard, and Safari, in particular whether its focus scrolls in the same way; the dark theme; a screen reader.

## Repairs
- 18 `fixed`: the search field is outside of the form, so Enter in it submits nothing. Enter in the number field still does.
- 19 `fixed`: the reason is directly below the button of the form and gets the focus when it appears, which scrolls it into view between the app bar and the navigation. It is no longer shown in the result above, so it appears once.
- 20 `fixed`: the entry says "The scan could not be removed from the list." The same hint appears if scanning a known ISBN could not resolve its open scan, because both use `ResolveAsync`.
- 21 `fixed`: text and buttons stay as they were confirmed until the answer.
- 22 `fixed`: the text is left out in the list and in the view of the owner. It remains when an entry without an owner is opened from the list, because the finding does not name that case.
- 23 `fixed`: "No matching series with an edition is part of the collection."

None is disputed.

## Follow-up candidates
_None_ beyond those in `00-lead.md`.

The prompt contained no intended solution or suspected cause.
