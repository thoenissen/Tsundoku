Role: reviewer
Commit: c3a788a92b36a51f3978d0132ce41e2b46892f0c
Verdict: #125: pass; #126: pass

No blocking findings, no new notes. Finding 1 is closed.

## #125

### Scope
Head c3a788a, base origin/main 163009a; repair delta against 156a10a. Outside `squad/work/`, the repair only changes `ScanPageAssignmentTests.cs`: one theory and its helper, nothing removed. That is what `06-implementer.md` describes, and its scope did not grow.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
_None._

### Previous findings
- #1: `closed`. `RescanDuringCoverChangesNothing` scans the same ISBN while the answer to `SetVolumeCover` is held back. It covers a stored and a missing cover, each with an answer that arrives and one that is lost.

### Checked
Each change was made in a clone of the head outside the repository and run with all client tests:

| Broken behavior | Result |
|---|---|
| `EndAssignment` moved in front of `SetVolumeCover` | the 4 new cases fail, the other 1295 pass |
| `CoverMissing` decided by `assignment.CoverImageId == null` instead of the cover in the store | the 2 new cases without a stored cover fail. 2 cases of `MissingVolumeIsCreatedWithCover` fail too, because `CreateAsync` never sets that property. |

- The second change is my own variant, so its result differs from the one in `06-implementer.md`; the conclusion is the same.
- The 58 tests of `ScanPageAssignmentTests` passed in 15 of 15 repeated runs, so the held-back answer shows no sign of a race.

### Follow-up candidates
- "Try again" can overwrite later edits of the volume: unchanged, described in `05-reviewer.md` and recorded in `00-lead.md`. The maintainer's answer is pending.

## #126

### Scope
As above. The repair does not touch this issue.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
_None._

### Previous findings
_None._

### Follow-up candidates
_None._

## Whole run

### Checks run
| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 640 file(s) need formatting.`, exit code 0 |
| `dotnet build -c Release` | 0 warnings, 0 errors |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | client 1299 passed, server 493 passed, 0 failed |

- The integration tests did not run, because Docker is not available; CI runs them. Neither production code nor server tests changed since the review in `05-reviewer.md`, which ran them against a local PostgreSQL 16 except for the two classes that need Docker.
- The layout check in Chromium was not repeated: nothing below `src/` changed, so the result in `05-reviewer.md` still applies.
