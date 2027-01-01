Role: lead
Commit: d57db63
Verdict: running

## Issues

### #37 ISBN assignment and unresolved scans
Depends on #33 (closed) and #35 (closed). No comments on the issue.

### #123 Prefer the larger cover in the metadata lookup
Depends on #119 (closed) and #120 (closed). No comments on the issue.

## Maintainer answers
Instructions given with the start of the run:
- Both issues are one run with one pull request.
- The merged pull request #124 describes the endpoints that show and store the covers found by the lookup. #37 uses them: show the cover with the proposal, and take it over when a volume is created.
- The layout of the changed pages is additionally checked in Chromium against a stubbed API, at phone and desktop width, in German and English. The check's scripts and screenshots are not committed.

Answers to the open questions of 01-planner.md (all as recommended):
1. Created offline: option a. Unsent scans stay in memory and are sent when the connection returns; the entry says that they are lost when the app is reloaded or closed offline.
2. Stored online: option a. Every unknown ISBN scanned in Receive is stored at once, and confirming the proposal resolves it. Concept 8.4 changes.
3. Assigning also receives: option a. One confirmation assigns the ISBN and marks the volume as received, with the usual undo; the date of receipt is the day of the confirmation.
4. Visibility: option a. Everyone sees, resolves and dismisses unresolved scans.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The implementer does the Chromium layout check, the reviewer repeats it independently | Both roles have a shell, and the browser and Playwright are pre-installed | lead |
| First plan revision: all blocking findings and all notes of 03-plan-reviewer.md go to the planner | The blocking findings follow from the concept and the answers; the notes are cheap to settle in the same revision | 03-plan-reviewer.md |
| Notes 13 to 17 of 05-plan-reviewer.md are adopted as suggested there and bind the implementer; 04-planner.md is not revised again | They settle behavior the plan leaves open and need no new design; for 15, an edition is not preselected when both publishers are known and differ | 05-plan-reviewer.md |
| Repair round 1 covers findings 18 and 19 and the notes 20 to 23 | All are in scope; the notes are misleading texts or missing feedback a user notices, and small to repair | 07-reviewer.md |
| Note 24 is not repaired | It needs the connection to break between two consecutive requests, and the next pull corrects it | 09-reviewer.md |

## Follow-up candidates
- Offer the cover and release date of the lookup for an existing volume that has none (01-planner.md)
- #39 should replace the in-memory queue of unsent scans by the outbox; until then they are also lost when the session has expired on reconnect (01-planner.md, 05-plan-reviewer.md)
- Fall back to the smaller Google Books cover when the download of the Open Library image fails (04-planner.md)

## Next step
The review passed. Waiting for the maintainer's decision on the three follow-up candidates, then publish
