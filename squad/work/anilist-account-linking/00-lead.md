Role: lead
Commit: 04482f927aa343b062d02392f00f94a5376afefb
Verdict: running

## Issues

### #30 AniList OAuth linking per user

- Depends on #29 (closed) and #16 (closed). The issue has no comments.
- #29 was merged with #108. Its description, section "Follow-up work", records two facts for this issue:
  - A browser returning from AniList to `/api/anilist/callback` sends neither the `X-CSRF` header nor the `SameSite=Strict` cookie, so the server rejects that request today.
  - The path `/api/anilist/callback` must not change, because users register this URL at AniList from now on (`/settings/system` shows it and `docs/anilist.md` describes it).

## Run requirements from the maintainer

- In addition to the tests, the layout of every changed page is checked in Chromium against a stubbed API, at phone and desktop width, in German and English. The implementer does it and records the checked combinations and results; the reviewer checks it independently.
- Questions to the maintainer are asked by the lead in the session chat.

## Environment

- `gh issue view` and `gh pr` do not work in this sandbox (no GraphQL). Use `gh api repos/thoenissen/tsundoku/issues/<N>`, `.../issues/<N>/comments` and `.../pulls/<N>`.
- Docker is not available; integration tests run in CI only.
- Chromium and a matching Playwright are pre-installed: `require('playwright')` works from any directory in Node and `chromium.launch()` needs no options. Do not install Playwright. Scripts and screenshots of the check stay outside the repository.

## Maintainer answers

1. May two users link the same AniList account? Yes, allowed (option A of `01-planner.md`).
2. Does unlinking ask for confirmation? Yes, inline (option A).
3. May concept section 11 gain an exception for `GET /api/anilist/callback` (no `X-CSRF` header, no sign-in), protected by a random `state` matched against an encrypted `SameSite=Lax` cookie valid for 15 minutes, with the authentication cookie staying `Strict`? Yes.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The first plan revision also addresses the notes 3 to 7 of the plan review | They are cheap to settle while the plan is being revised | `03-plan-reviewer.md` |
| The notes #8 and #9 of the approving review are settled during implementation, without another plan revision | Both are small and unambiguous | `05-plan-reviewer.md` |
| The implementer's small deviations (failure reporting of the client, `401` on unlink for a missing user, cut names, no navigation after leaving the page, token request headers) are accepted | They change no behavior the issue or the concept fixes | `06-implementer.md` |

## Follow-up candidates

- #74 (clean up unused cover images) counts only series and volumes as users of an image; stored avatars would be a further use. Source: `01-planner.md`. Open.

- `/settings` overflows on phones when the version text contains the commit hash. Source: `06-implementer.md`. Dropped: the merged `main` (#109) already fixes it, confirmed in `07-reviewer.md`.

## Next step

The review passed. Waiting for the maintainer's decision on #74, then publish.
