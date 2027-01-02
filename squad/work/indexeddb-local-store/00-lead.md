Role: lead
Commit: 07c5a95
Verdict: running

## Issues
### #38 IndexedDB local store
- Depends on #18 (closed).
- Comment on the issue: after the server is restored from a backup, its change sequence can be lower than the cursor a client has persisted. `GET /api/sync/changes?since={cursor}` then skips every change made after the restore until the sequence passes that cursor. Once the cursor is persisted, the client needs a way to detect this and load the collection again from the start. This is part of the run.
- Related open issues of the same milestone, not part of this run: #39 (durable command outbox), #40 (background synchronization triggers), #41 (service worker caching and persistent storage), #42 (online/offline UX and expired session), #75 (refused cover uploads in the outbox).

## Run instructions
From the task that started this run:
- Verify in Chromium against a stubbed API that the collection appears from the local store after a reload.
- If pages change, verify their layout at phone and desktop width, in German and English.
- The maintainer merges the pull request.

## Maintainer answers
- What happens when the user signs out while offline (`01-planner.md`)? Option A: the sign-out is disabled while offline.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The Chromium check is part of the implementer's work and is repeated independently by the reviewer | The lead performs no role | Run instructions |
| The notes 4 to 7 of `03-plan-reviewer.md` are routed with the blocking findings | They concern the sign-out criterion, conventions and outdated documentation, and a revision is due anyway | `03-plan-reviewer.md` |

## Follow-up candidates
- Covers and avatars stay in the HTTP cache of the browser after the sign-out (`01-planner.md`): undecided.

## Next step
Plan revision 1 of 2: a fresh planner writes `04-planner.md`; then a fresh plan reviewer writes `05-plan-reviewer.md`.
