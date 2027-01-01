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

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The implementer does the Chromium layout check, the reviewer repeats it independently | Both roles have a shell, and the browser and Playwright are pre-installed | lead |

## Follow-up candidates
- Offer the cover and release date of the lookup for an existing volume that has none (01-planner.md)
- #39 should replace the in-memory queue of unsent scans by the outbox (01-planner.md)

## Next step
Waiting for the maintainer's answers to the four open questions of 01-planner.md; then the planner folds them into a new plan
