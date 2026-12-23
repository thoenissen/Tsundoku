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

## Follow-up candidates

- No order issue (#24 to #27) covers the "has open orders" filter of the overview. Source: `01-planner.md`. Undecided.

## Next step

Plan reviewer reviews `02-planner.md` and writes `03-plan-reviewer.md`.
