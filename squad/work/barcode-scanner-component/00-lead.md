Role: lead
Commit: 5c1aaf6
Verdict: running

## Issues

- #34 "Barcode scanner component" (label `client`, milestone M4). Depends on #12 (closed). No comments.

## Maintainer answers

- Instruction at the start of the run: in addition to the normal checks, the layout of the changed pages is checked in Chromium against a stubbed API, at phone and desktop width, in German and in English. The implementer and the reviewer each do this check and report what they looked at. Chromium and Playwright are pre-installed in the sandbox (`require('playwright')` works from any directory, `chromium.launch()` needs no options). Scripts and screenshots stay outside the repository.
- Question 1 of `01-planner.md` (where the scanner is reachable): option A, `/scan` shows the scanner and the last scanned ISBN.
- Question 2 of `01-planner.md` (vendoring `zxing-wasm` 3.1.9): option A, yes.
- General: the concept is not law. Where a better solution exists, the run may deviate from it; the concept is then updated in the same pull request (`AGENTS.md`).

## Decisions

| Decision | Reason | Source |
|---|---|---|

## Follow-up candidates

- The client's JavaScript modules have no automated tests in CI (`01-planner.md`). Undecided.

## Next step

Planner folds the answers into `02-planner.md`, then the plan reviewer writes `03-plan-reviewer.md`.
