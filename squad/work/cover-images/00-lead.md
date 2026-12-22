Role: lead
Commit: 5096442fc2ca540573e0081a7c1a5d0a72815342
Verdict: running

## Issues

- #17 Cover image storage. Depends on #15 (closed). No comments.
- #72 Serve AniList search covers from a server cache. Depends on #16 (closed) and #17 (part of this run). No comments.

## Maintainer answers

- Q1 (anti-CSRF header on cover requests): option A. Only `GET` requests for covers are exempt; the concept is updated.
- Q2 (accepted cover files): option A. JPEG, PNG and WebP up to 5 MB.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Both issues are one run on branch `claude/funny-pasteur-bwxtym` | The session designates the branch | Session setup |
| Issues are read with `gh api repos/thoenissen/tsundoku/issues/<N>` and `.../comments` | `gh issue view` needs GraphQL, which this environment refuses | Session setup |
| Finding 1 of `03-plan-reviewer.md` is accepted: the plan follows section 6.1 of the concept, so an uploaded cover can be created with a client-generated ID | Keeps the concept as it is; a server-assigned ID would be a deviation only the maintainer can approve | `03-plan-reviewer.md` |
| Notes 2 to 5 of `03-plan-reviewer.md` are routed with the revision | A revision is needed anyway and the notes are small | `03-plan-reviewer.md` |

## Follow-up candidates

- Nothing removes unreferenced cover images or the image data of soft-deleted ones, so both stay in the database and in backups (`01-planner.md`). A cleanup must respect that an uploaded cover stays unassigned until its command arrives (`04-planner.md`). Undecided.

## Next step

First plan revision: a fresh planner writes `04-planner.md`; then a fresh plan reviewer writes `05-plan-reviewer.md`.
