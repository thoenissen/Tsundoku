Role: lead
Commit: 5096442fc2ca540573e0081a7c1a5d0a72815342
Verdict: running

## Issues

- #18 Client data layer, command API and change feed. Depends on #15 and #10. No maintainer comments.

## Maintainer answers

- Q1 (a change to an entity another user has deleted in the meantime): option A, the deletion stands. The later change is refused and logged.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Work on branch `claude/confident-gauss-q3ghzy` | The session designates it | session |
| A fourth command result, `Rejected`, for invalid or impossible commands | Applied, duplicate and conflict cannot express a refusal | `01-planner.md` |
| A bulk status change is several `SetVolumeStatus` commands in one request | Each volume keeps its own version and result | `01-planner.md` |
| `MainLayout` pulls the feed once after sign-in | Otherwise nothing fills the store; other triggers stay with #40 | `01-planner.md` |

## Follow-up candidates

- #39: commands sent late need the time of the action, otherwise `ReceivedAt` is the upload time (`01-planner.md`); undecided.
- #38: after a server restore a persisted cursor can be ahead of the server, and the client misses changes (`01-planner.md`); undecided.

## Next step

Planner folds the answer into `02-planner.md`, then the plan reviewer writes `03-plan-reviewer.md`.
