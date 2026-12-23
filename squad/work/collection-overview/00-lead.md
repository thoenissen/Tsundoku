Role: lead
Commit: 6f1e2900341b04ff5515c44b636ba20907b0e08a
Verdict: running

## Issues

- #20 Collection overview page. Depends on #18 (closed) and #19 (closed). No comments.

## Maintainer answers

The maintainer chose option A for all four open questions of `01-planner.md`:

1. Missing volumes: a series has missing volumes when at least one recorded volume is neither received nor ordered (`NotOwned` or `Wishlist`).
2. Volume counts: per language. With a language selected, the missing filter regards only that language.
3. List/grid: one adaptive view, a list on phones and a grid of cards on wider screens, without a switch.
4. Search and filters are kept until the app is reloaded or closed.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Work on `claude/modest-bell-v2loaa` | Branch designated by the session | Session |
| Keep `HasLoadFailed` and the `Collection.LoadFailed` text in scope | Without them the page shows the loading indicator forever when the first pull fails | `02-planner.md`, `03-plan-reviewer.md` note 3 |
| Check the layout at 768 px as well as 360 px and 1280 px | At 768 px the content area is only 464 px wide and still has one column | `03-plan-reviewer.md` note 1 |
| No plan revision; the implementer follows the notes of the plan review | The notes are small and do not change the design | `03-plan-reviewer.md` |
| Repair round 1 covers finding 1 and the note 2 of the review | Both are small test gaps in the same area | `05-reviewer.md` |

## Follow-up candidates

- No order issue (#24 to #27) covers the "has open orders" filter of the overview. Source: `01-planner.md`. Undecided.

## Next step

Implementer repairs both points of `05-reviewer.md` (round 1) and writes `06-implementer.md`, then a fresh reviewer.
