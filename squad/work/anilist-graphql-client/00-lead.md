Role: lead
Commit: 5854438b9d48e9469f951b42724cfb0d4b5d4a93
Verdict: running

## Issues

- #16: AniList GraphQL client. Depends on #10 (BFF authentication with Keycloak), which is closed. No comments.

## Maintainer answers

- May the server use the new package `Microsoft.Extensions.Http.Resilience`? Yes, use the package (option A of `01-planner.md`).

## Decisions

| Decision | Reason | Source |
|---|---|---|
| GitHub is accessed with `gh api repos/thoenissen/tsundoku/issues/<N>` (and `/comments`) instead of `gh issue view` | The session's GitHub access serves REST only | Session environment |
| Notes #2 to #5 of the plan review are part of the first plan revision | Small gaps in tests and documentation that are cheap to close in the same revision | `03-plan-reviewer.md` |
| Notes #7 and #8 of the second plan review go to the implementer; no further plan revision | Both are details of wording and test setup that the implementer reads in the review | `05-plan-reviewer.md` |
| The implementer's deviations are accepted | They are internal and change no behavior a user sees | `06-implementer.md` |
| Notes #2 and #3 of the review are part of the first repair round | Two small missing tests, cheap to add next to the blocking one | `08-reviewer.md` |

## Follow-up candidates

- For #19: the Content Security Policy blocks AniList cover images in search results (`01-planner.md`). Undecided.
- For #19: adult titles can appear in the search results, because the query in the issue and the concept has no filter (`03-plan-reviewer.md`, note #6). Undecided.
- Live 429 responses of AniList carry `X-RateLimit-Reset`; it could shorten the wait when `Retry-After` is missing (`06-implementer.md`). Undecided.

## Next step

First repair round: a fresh implementer addresses `08-reviewer.md` and writes `09-implementer.md`; then a fresh reviewer writes `10-reviewer.md`.
