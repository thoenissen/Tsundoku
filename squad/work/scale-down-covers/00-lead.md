Role: lead
Commit: 2daf40b7c54858c8678db99e4de2ac4062e74d5c
Verdict: running

## Issues
- #85 "Scale down large cover photos before the upload". Depends on #22 (closed). No comments.

## Maintainer answers
- Question 1 of `01-planner.md` (hint below the cover button): option a, change it to the proposed texts in `en` and `de`.
- Question 2 of `01-planner.md` (upper bound for the original file): option a, 50 MB; larger files get the existing refusal message.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| Branch `claude/charming-wozniak-qeptyw` | Designated by the session | session |
| Roles read issues with `gh api repos/thoenissen/Tsundoku/issues/<N>` (and `/comments`) | Only the REST API of `gh` works in this session | session |
| Own JavaScript function instead of `RequestImageFileAsync` | The issue names the method as a possibility only; the planner measured that it never completes for an unreadable file and loses the photo when the page is left, which fails two acceptance criteria | `01-planner.md` |

## Follow-up candidates
None yet.

## Next step
Plan approved in `03-plan-reviewer.md`. Implementer implements `02-planner.md` and writes `04-implementer.md`; then the reviewer writes `05-reviewer.md`.
