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
| Notes 6 and 7 of `05-plan-reviewer.md` are part of the implementation | Small, internal, and the reviewer proposes them for this run; no plan revision needed | `05-plan-reviewer.md` |
| The extra helper `CoverEndpoints.RestrictToSameOrigin` is accepted | Internal; shares one header between both cover endpoints | `06-implementer.md` |
| Findings 8 and 9 and note 10 of `07-reviewer.md` go into the first repair round | All in scope; the note is small and in the same files | `07-reviewer.md` |

## Follow-up candidates

- Nothing removes unreferenced cover images or the image data of soft-deleted ones, so both stay in the database and in backups (`01-planner.md`). A cleanup must respect that an uploaded cover stays unassigned until its command arrives (`04-planner.md`). Undecided.
- For #39: what the outbox does with a command whose cover upload is finally refused (409, 413 or 415); the cover columns of series and volumes are foreign keys, so the command could not be saved (`05-plan-reviewer.md`). Undecided.

## Next step

`09-reviewer.md` passes. Waits for the maintainer's decision on both follow-up candidates; then section 7 (publish).

Maintainer decision: both follow-ups become issues (cleanup: issue #74; refused uploads: issue #75). Next: publish.
