Role: lead
Commit: 90cd0915f7087fbaaf3282ee1dc2923bc106cde8
Verdict: running

## Issues

- **#91 Delete an order**: depends on #24 (closed) and #25 (closed). No comments.
- **#95 Add a volume to an existing order**: depends on #25 (closed) and #26 (closed). No comments.

## Maintainer answers

- With the start of the run (applies to both issues): in addition to the automated tests, check the layout of the changed pages in Chromium against a stubbed API, at phone and desktop width, in German and English. The implementer does this check and the reviewer repeats it; the scripts and screenshots stay outside the repository.
- Q1 (#91), volumes of open items of a deleted order: A, the same rule as for cancelling an item.
- Q2 (#91), order with delivered items: A, it can be deleted; received volumes stay received with their date.
- Q3 (#95), volume that is already open in the order: A, the picker does not offer it; a volume whose item was cancelled can be added again.
- Q4 (both), placement and texts: A, as in the plan, including the changed text `CreateOrder.VolumeUnavailable`.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| The test notes 1, 2 and 4 of the plan review are part of the implementation; note 3 needs no change | They close gaps in the tests the plan names, without changing the approach | `03-plan-reviewer.md` |

## Follow-up candidates

- German labels "Bestellungen" and "Einstellungen" of the bottom navigation touch each other at 390 px and are cut off at 360 px, on every page (`04-implementer.md`): issue #104.

## Next step

The review of `055f6ee` passed (`05-reviewer.md`), then `origin/main` with #103 was merged without conflicts. A fresh reviewer checks the merged head and writes `06-reviewer.md`; then delete this directory and open the pull request.
