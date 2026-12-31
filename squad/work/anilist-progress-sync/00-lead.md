Role: lead
Commit: cefe6011228847cd5d7de01d3b7a1cb46c828701
Verdict: running

## Issues

- #31 AniList progress sync. Depends on #30 (closed) and #15 (closed). No comments.

## Maintainer answers

- With the start of the run: when pages change, additionally check their layout in Chromium against a stubbed API, at phone and desktop width, in German and English. Questions to the maintainer are asked in German in the session.
- Q1 (progress on unlinking or linking another account): option A, delete it; the unlink confirmation says so. An expired link keeps the progress.
- Q2 (manual sync): option A, endpoint only. The button is a follow-up candidate.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Limit the manual sync to one per user every 60 seconds; write only changed progress, so `SyncedAt` is the last sync that changed an entry | Internal; the issue asks only for a throttle, and unchanged writes would resend all progress hourly | `02-planner.md` |
| The six notes of the plan review are part of the implementation. Note 1 is met when a deadlock leads to the outcome `Failed` or a retry instead of a `500` in the code this run touches | They close gaps in correctness and test coverage without changing the scope | `03-plan-reviewer.md` |
| Integration tests may be run locally against the PostgreSQL 16 of the sandbox from an uncommitted copy of the tree outside the repository; the committed fixture stays on Testcontainers | Docker is not available, and most of the sync behavior is covered by integration tests only | Lead |
| Route the reviewer's note on `docs/anilist.md` as a small repair | The sentence can be misread; the fix is one sentence | `05-reviewer.md` |

## Follow-up candidates

- Button for the manual sync on `/settings` (`01-planner.md`). Undecided.
- The other writers of `AppUser` (`AccountApiEndpoints`, `UserProvisioningService`) do not take the change sequence lock first, so they can deadlock with a sync or a link (`03-plan-reviewer.md`). Undecided.

## Next step

The implementer repairs the note of `05-reviewer.md` (`06-implementer.md`), then a fresh reviewer checks the repair (`07-reviewer.md`). In parallel, waiting for the maintainer's decision on the two follow-up candidates; then publish.
