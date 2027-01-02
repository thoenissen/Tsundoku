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
| All blocking findings of `03-plan-reviewer.md` (1, 2, 3, 8) go into the first plan revision, and so do its notes 4, 5, 6 and 9 | The notes each name an effect on the user that the revision can cover at low cost | `03-plan-reviewer.md` |
| Finding 7 stays out of the run | The run's issues do not bind changes to a user; it fits #42 | `03-plan-reviewer.md` |
| Finding 10 of `05-plan-reviewer.md` and its notes 11 to 14 go into the second plan revision | 10 blocks; 11 to 13 prevent lost or unseen results, 14 names existing tests the plan misses | `05-plan-reviewer.md` |

## Follow-up candidates

- Receive the volume without another tap if the app was closed while its ISBN assignment was waiting (`04-planner.md`): open.
- Let the user discard a single waiting change that the server can never process (`01-planner.md`): open.
- Check whether #128 is obsolete after this run (`01-planner.md`): open.
- Waiting changes are sent in the name of whoever signs in next after an expired session (`03-plan-reviewer.md`, finding 7): open.

## Next step

`07-plan-reviewer.md` approves #39 and leaves one blocking finding for #75 (15, a looked-up cover replaces a waiting chosen cover) after the second and last revision. Waiting for the maintainer, asked in the chat: implement `06-planner.md` with findings 15 to 19 as binding additions (recommended), or a further plan revision and review first.
