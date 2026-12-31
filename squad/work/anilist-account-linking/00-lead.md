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

None yet.

## Decisions
| Decision | Reason | Source |
|---|---|---|

## Follow-up candidates

- #74 (clean up unused cover images) counts only series and volumes as users of an image; stored avatars would be a further use. Source: `01-planner.md`. Open.

## Next step

Waiting for the maintainer's answers to: sharing one AniList account between users, confirmation before unlinking, and the additions to concept section 11 (callback without `X-CSRF` and without sign-in). Then the planner folds them into `02-planner.md`.
