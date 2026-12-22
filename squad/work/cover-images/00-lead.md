Role: lead
Commit: 5096442fc2ca540573e0081a7c1a5d0a72815342
Verdict: running

## Issues

- #17 Cover image storage. Depends on #15 (closed). No comments.
- #72 Serve AniList search covers from a server cache. Depends on #16 (closed) and #17 (part of this run). No comments.

## Maintainer answers

_None._

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Both issues are one run on branch `claude/funny-pasteur-bwxtym` | The session designates the branch | Session setup |
| Issues are read with `gh api repos/thoenissen/tsundoku/issues/<N>` and `.../comments` | `gh issue view` needs GraphQL, which this environment refuses | Session setup |

## Follow-up candidates

- Nothing removes unreferenced cover images or the image data of soft-deleted ones, so both stay in the database and in backups (`01-planner.md`). Undecided.

## Next step

Waits for the maintainer's answers to Q1 (anti-CSRF header on cover GET requests) and Q2 (allowed types and size limit) of `01-planner.md`; then the planner folds them into `02-planner.md`.
