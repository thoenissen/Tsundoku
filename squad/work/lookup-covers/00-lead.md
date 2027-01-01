Role: lead
Commit: 163009af986bd3bd4179487c36583862d250a43d
Verdict: running

## Issues
- #125 Offer the cover and release date of the lookup for existing volumes. Depends on #37 (closed). No comments.
- #126 Fall back to the smaller cover if the larger one cannot be downloaded. Depends on #123 (closed). No comments.

## Maintainer answers
- Given with the start of the run: one run and one pull request for both issues. The layout of the changed pages is additionally checked in Chromium against a stubbed API, at phone and desktop width, in German and English. Questions to the maintainer are asked in the session, in German. The maintainer merges.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The implementer makes the Chromium layout check, the reviewer repeats it independently | It belongs to producing and checking the change, not to the lead | maintainer's start instruction |
| Layout scripts and screenshots stay outside the repository | They are verification aids, not part of the change | lead |

## Environment
- `gh issue view` and other GraphQL-based commands are refused here; read issues with `gh api repos/thoenissen/tsundoku/issues/<N>` and `.../issues/<N>/comments`.
- Docker is not available; run tests with `--filter "Category!=Integration"`.
- Chromium and Playwright for Node are pre-installed (`require('playwright')`, `chromium.launch()`).

## Follow-up candidates
_None._

## Next step
Waiting for the maintainer's answer to Q1 in `01-planner.md` (take over with the assignment, checkboxes, or a separate step) and the confirmation of the UI texts. Then the planner folds the answer into a new plan handover.
