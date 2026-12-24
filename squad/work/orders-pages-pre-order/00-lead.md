Role: lead
Commit: eef5e5857cc4fb24275319e617b48b27e641842e
Verdict: running

## Issues
- #25 Orders list and detail pages. Depends on #24 (closed). No maintainer comments.
- #27 Pre-order derivation and display. Depends on #24 (closed). No maintainer comments.

## Maintainer answers
- Q1 (#25), may price and expected delivery date of an item be edited on the order page: yes, with a small form per item (option a).
- Q2 (#25), what the total price contains: the known prices of the items that are not cancelled, with a note when prices are missing (option a).
- Q3 (#25), what the list shows when opened: open orders; all and completed can be selected (option a).
- Q4 (#27), may the change feed return the configured time zone to the client, although concept 6.2 says `SystemSetting` is never synchronized: yes, only the value of the time zone; concept 6.2 is updated in the same pull request (option a).

## Decisions
| Decision | Reason | Source |
|---|---|---|
| Work on `claude/blissful-bardeen-i44l7k` | The session designates this branch | `squad/lead.md` section 1 |
| Use `gh api` (REST) instead of `gh issue`/`gh pr` | GraphQL and porcelain commands are refused in this session | Session environment |
| First plan revision covers the blocking finding 1 and the notes 2 to 6 | The notes are small and concrete, and the plan is revised anyway | `03-plan-reviewer.md` |
| `origin/main` with #94 is merged before the implementation; the existing `CollectionStore.GetOrderItems()` is reused, and only `GetOrderItemsOfVolume` is added | #94 already added the method with the planned signature | `05-plan-reviewer.md`, finding 7 |
| The documentation comments of `ChangeFeedService` and `SyncChangesResponse` are updated to cover the time zone | They become incomplete with the change | `05-plan-reviewer.md`, finding 8 |
| The implementer's small deviations are accepted, including "– (prices missing)" for an order without any known price | They stay within the maintainer's answer to Q2 and the issue | `06-implementer.md` |
| The first repair round covers the blocking finding 9 and the notes 10 to 12 | The notes are small and lie in files of this change | `07-reviewer.md` |

## Follow-up candidates
- User interface for adding a volume to an existing order (`01-planner.md`, #25): undecided.
- Date of receipt on the volume page uses the browser's time zone (`01-planner.md`, #27): undecided.
- After a failed validation, the first tap on "Save" can do nothing, because the removed error text moves the button (`07-reviewer.md`, #25; also on `main`): undecided.

## Next step
The review passed (`09-reviewer.md`). Waits for the maintainer's decision on the three follow-up candidates; then the approved issues are created, this directory is deleted, and the pull request is opened.
