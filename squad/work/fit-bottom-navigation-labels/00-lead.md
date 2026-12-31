Role: lead
Commit: f241e81b4f24531b117cca8b044926c81c9f2349
Verdict: running

## Issues

- #104 "Fit the German labels of the bottom navigation on phones". Depends on #12 (closed). No comments.

## Maintainer answers

- Given with the start of the run: in addition to the tests, check the layout of the changed pages in Chromium against a stubbed API, at phone and desktop width, in German and English.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| The implementer and the reviewer each run the Chromium check and record widths, languages and measurements in their handovers; its scripts and screenshots stay outside the repository | The maintainer asked for the check, not for a new test dependency | lead |
| No plan revision. The Chromium check compares fractional text and box widths, and also measures Roboto loaded in the scratchpad | Both notes of the plan review sharpen the check without changing the plan | `02-plan-reviewer.md` |

## Follow-up candidates

- Wrap a long version text on the settings page, which widens `/settings` beyond a phone's screen (`01-planner.md`). Undecided.

## Next step

The review passed (`04-reviewer.md`). The run waits for the maintainer's decision on the follow-up candidate; then section 7 of `squad/lead.md` (delete this directory, open the pull request).
