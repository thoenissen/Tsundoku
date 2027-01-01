Role: lead
Commit: 163009af986bd3bd4179487c36583862d250a43d
Verdict: running

## Issues
- #125 Offer the cover and release date of the lookup for existing volumes. Depends on #37 (closed). No comments.
- #126 Fall back to the smaller cover if the larger one cannot be downloaded. Depends on #123 (closed). No comments.

## Maintainer answers
- Given with the start of the run: one run and one pull request for both issues. The layout of the changed pages is additionally checked in Chromium against a stubbed API, at phone and desktop width, in German and English. Questions to the maintainer are asked in the session, in German. The maintainer merges.
- Q1 (#125, how the values are taken over): option A as recommended. The missing cover and release date are taken over with the assignment, and the form announces them. The maintainer was shown the four texts in German and English together with the question and accepted the recommendation, so the texts are confirmed. The maintainer was also told that a date is only taken over if the source knows the day, and that last write wins (concept 9) applies to changes of another device that are not synchronized yet.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The implementer makes the Chromium layout check, the reviewer repeats it independently | It belongs to producing and checking the change, not to the lead | maintainer's start instruction |
| Layout scripts and screenshots stay outside the repository | They are verification aids, not part of the change | lead |
| Notes 1, 3, 4, 5, 6 and 8 of `03-plan-reviewer.md` are part of the implementation; no plan revision | They are small and complete the plan without changing its approach | 03-plan-reviewer.md |
| Notes 2 and 7 go into the review notes of the pull request | The retry keeps its existing behavior and is not a regression; the endpoint behavior is proved by integration tests only | 03-plan-reviewer.md |
| Note 1 of `05-reviewer.md` goes to the implementer as a repair round (tests only) | The documentation promises the order, and no test protects it | 05-reviewer.md |

## Environment
- `gh issue view` and other GraphQL-based commands are refused here; read issues with `gh api repos/thoenissen/tsundoku/issues/<N>` and `.../issues/<N>/comments`.
- Docker is not available; run tests with `--filter "Category!=Integration"`.
- Chromium and Playwright for Node are pre-installed (`require('playwright')`, `chromium.launch()`).

## Follow-up candidates
- "Try again" of an unanswered assignment resends the stored `UpdateVolume` with every value of the volume, so it can overwrite later edits if the first request was never stored (`05-reviewer.md`, `03-plan-reviewer.md` note 2). Maintainer: create an issue. issue #128

## Next step
`07-reviewer.md` passes both issues. Waiting for the maintainer's answer on the follow-up candidate (recommended: issue with `bug`, `client`, milestone M7). Then section 7 of `squad/lead.md`: delete this directory and open the pull request.
