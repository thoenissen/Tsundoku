Role: lead
Commit: 64150100258f4105557486607048353c6de0727c
Verdict: running

## Issues

- **#39 Durable command outbox.** Depends on #38 (closed). Maintainer clarifications:
  - Comment on the issue: a volume marked as received offline must get the time of the action, not of the upload. `SetVolumeStatusCommand` should carry an optional timestamp that is used for `ReceivedAt` when present.
  - Merged pull request #127 (follow-up work): the in-memory queue of unsent scans (`UnresolvedScanQueue`) has to be replaced by the durable outbox in this issue.
- **#75 Handle permanently refused cover uploads in the outbox.** Depends on #17 (closed) and #39 (part of this run). No comments.

Related open issues that are not part of the run: #40 background synchronization triggers, #41 service worker caching and persistent storage, #42 online/offline UX and expired session handling, #128 repeated ISBN assignment, #130 cached covers on sign-out.

## Additional request of the maintainer

Besides the tests, a check in Chromium against a stubbed API: changes made offline survive a reload and are sent once the network is back; and the layout of the changed pages in phone and desktop width, in German and English. Its result belongs in the implementer's handover and is checked by the reviewer.

## Maintainer answers

Questions of `01-planner.md`; the maintainer chose option A for all of them:

- Q1, signing out with waiting changes: the app asks first and names the number of changes.
- Q2, place of a late refusal: a notice on every page with title and reason, until it is closed, also after a restart.
- Q3, waiting undo of a receipt after somebody else received the volume again: it is sent, last write wins; section 7.1 of the concept changes.
- Q4, page while a cover waits for its upload: the previous cover with a hint.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| Roles read issues with `gh api repos/thoenissen/tsundoku/issues/<N>` and `.../comments` | `gh issue view` is refused in this environment | environment |

## Follow-up candidates

- A waiting ISBN assignment loses its receipt if the app is closed before the answer (`01-planner.md`): open.
- Let the user discard a single waiting change that the server can never process (`01-planner.md`): open.
- Check whether #128 is obsolete after this run (`01-planner.md`): open.

## Next step

The planner folds the answers into `02-planner.md`; then the plan reviewer writes `03-plan-reviewer.md`.
