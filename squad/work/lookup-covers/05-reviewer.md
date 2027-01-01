Role: reviewer
Commit: 156a10a872134483d32a10805fae7d7a5d33dd08
Verdict: #125: pass; #126: pass

No blocking findings, one note.

## #125

### Scope
Head 156a10a, base origin/main 163009a; full review. The diff is what `04-implementer.md` describes.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | note | `tests/Tsundoku.Client.Tests/Features/Scan/ScanPageAssignmentTests.cs`; `VolumeAssigner.SendAsync` | The comment of `SendAsync` and `docs/architecture.md` promise that a scan of the same ISBN changes nothing until the cover command is answered. No test protects this: with `EndAssignment` moved in front of `SetVolumeCover`, all tests still pass. A lost or rejected answer to `SetVolumeCover` has no test either. The code is right: a temporary test of a rescan during the request and of a lost answer passed on the head and failed with the moved call. No acceptance criterion depends on it, so it does not block. | Add a test like `RescanDuringAssignmentChangesNothing` that holds back the answer to `SetVolumeCover`, with a second case in which the answer is lost and the result shows `CoverMissing`. |

### Previous findings
_N/A._

### Checked
- Criteria: every criterion holds and has a test. `GapsOfVolumeAreFilled` and `AssigningIsbnAddsMissingReleaseDate` (missing values), `ValuesAddedMeanwhileAreKept` and `AssigningIsbnKeepsOtherValues` (existing values), `FailedCoverStillAssignsIsbn` (cover not stored). The new texts exist in `en` and `de` as confirmed by the maintainer.
- Plan: the two listed deviations are justified; I found no other. Notes 1, 3, 4, 5 and 6 of the plan review are done.
- Tests are effective. Each of these changes in a clone made at least one test fail: existing date replaced; hidden cover offered; offers missing in `GetLayout()`; seen `BaseVersion` not kept; store not read again; newer cover replaced; cover sent after a rejection; stored cover ID not kept.
- A failed pull after an unanswered cover command does not hide the missing cover: `SyncService.PullAsync` discards the pending command in every case.

### Follow-up candidates
- **"Try again" can overwrite later edits of the volume.** Pre-existing; the lead already accepted it for this run as note 2 of the plan review. `VolumeAssigner.RetryAsync` sends the stored `UpdateVolume` again, and it carries every value of the volume. Example: the answer to an assignment is lost and the server has not stored it; the user then changes the release date or the list price on the page of the volume and taps "Try again" on `/scan`; the old values replace the new ones. Before this run the release date was replaced by the old value as well, now by the looked-up one if the volume had none.

## #126

### Scope
As above.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
_None._

### Previous findings
_N/A._

### Checked
- Criteria: every criterion holds and has a test. `SmallerCoverReplacesUnavailableOne` (shown and stored), `SmallerCoverIsNotLoadedNeedlessly` (nothing changes), `UnavailableCoversAreReported` (502).
- Tests are effective. Each of these changes made at least one test fail: no fallback in the endpoints; fallback tried first; chain drops the smaller address; property not `required`.
- `StoreFromUrlAsync` downloads before it uses the context, so the second attempt starts clean. Cache headers are only set after a successful download. Both addresses come from the server's own lookup, and the authorization of the endpoints is unchanged.
- No deviations from the plan; note 8 of the plan review is done.

### Follow-up candidates
_None._ Covers that stay unassigned after a rejected assignment are already covered by the open issue #74.

## Whole run

### Checks run
| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 640 file(s) need formatting.`, exit code 0 |
| `dotnet build -c Release` | 0 warnings, 0 errors |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | client 1295 passed, server 493 passed, 0 failed |
| All server tests in a clone outside the repository, fixture changed there to a local PostgreSQL 16 | 808 passed, 12 failed |

Docker is not available. The 12 failures are all tests of `ContainerImageTests` and `PostgreSqlContainerTests`, which need it. These two classes and the image `postgres:19` are not verified here; CI runs them. The database server was stopped and the clone removed.

### Layout check in Chromium
Own script, Chromium 159.0.8154.112, client published from the head, policy read from the source of the server, stubbed `/api`, service workers blocked. Phone 390 x 844, desktop 1280 x 800.

| State | Phone de | Phone en | Desktop de | Desktop en |
|---|---|---|---|---|
| 1. Cover and release date missing | pass | pass | pass | pass |
| 2a. Only the cover missing | pass | pass | pass | pass |
| 2b. Only the release date missing | pass | pass | pass | pass |
| 3. Nothing missing, no hint | pass | pass | pass | pass |
| 4. New volume, no hint | pass | pass | pass | pass |
| 5. Result with the new cover | pass | pass | pass | pass |
| 6. Result after a cover that could not be stored | pass | pass | pass | pass |
| 7. Hint together with "already has another ISBN" | pass | pass | pass | pass |
| 8. Rejected assignment, hint and reason | pass | pass | pass | pass |
| 9. Looked-up cover could not be shown, hint only names the date | pass | pass | pass | pass |
| 10. Volume already received, "Assign ISBN" | pass | pass | pass | pass |
| 11. Result after only the release date was added, old cover kept | pass | pass | pass | pass |

- Checked by script: exact hints and language; hints between selection and button and not covered; button reachable; no horizontal scrolling; no text outside the page, cut off, overlapping or leaving its card; no resource key; no unexpected console message or policy violation. For 5, 6, 8 and 11 also the values the stub stored. The browser's messages about the blocked service worker and the stubbed 502 were ignored.
- All 48 screenshots of the table were also looked at, without a defect.
- In addition, by script: all states at 320 x 640 in both languages, and states 1 and 6 in the dark theme at all three sizes; all passed. Of these, six screenshots were looked at.
- Three deliberately broken layouts were reported by the script.
- In the first run state 8 failed in all combinations, because the stub sent an error name that does not exist. With a valid name it passed.
- Long entries of the native lists are cut off at their end, as before this change.
- Not checked: other browsers and real devices.
