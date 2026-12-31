Role: lead
Commit: 9c9aeba4d2267997701aeaddd82ba65ae184b767
Verdict: running

## Issues
- #28 "Dashboard" (milestone M2 – Orders, label client). Depends on #24 (closed) and #27 (closed). No comments.

## Maintainer answers
- With the start of the run: besides the tests, the layout of the changed pages is checked in Chromium against a stubbed API, in phone and desktop width, in German and English.
- Question 1 of `01-planner.md` (section without entries): option A. Empty sections are hidden; if there is nothing at all, one text says so.
- Question 2 of `01-planner.md` (target of an overdue delivery): option A. The entry opens the order.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| Issues are read with `gh api repos/thoenissen/tsundoku/issues/<N>` (and `/comments`) | Only the REST API is served in this environment; `gh issue view` is refused | environment |
| Integration tests are left to CI | Docker is not available here | `docker info` |
| The wording of the new texts is not asked separately; it is named in the pull request instead | The question on empty sections showed the German empty text; the other texts are short labels that are easy to change in review | `02-planner.md` |
| The three notes of the plan review are taken into the implementation without a new plan | They add tests and fix the list keys; the approach does not change | `03-plan-reviewer.md` |
| The implementer runs the layout check; its stub and scripts stay outside the repository | It needs the finished change and may lead to corrections of it | `02-planner.md` |

## Follow-up candidates
- At 320 px width, the German labels "Bestellungen" and "Einstellungen" in the bottom navigation are cut off with an ellipsis (`04-implementer.md`): open

## Next step
Repair round 1 for finding #1 of `05-reviewer.md` in `06-implementer.md`, then a fresh review. The follow-up candidate is put to the maintainer meanwhile.
