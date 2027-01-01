Role: lead
Commit: e2c8e776224203fecb6c3c5c5f4a559c7cdd442e
Verdict: running

## Issues

- #33 Metadata providers (DNB, Google Books, Open Library). Depends on #17 (Cover image storage), closed. The issue has no comments.

## Maintainer answers

- Run instruction: when pages change, additionally check their layout in Chromium against a stubbed API, in phone and desktop width, in German and English. Questions to the maintainer are asked in German.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Read MARC 245 in addition to 490/800/830 and extend concept 8.2 accordingly | Extends the concept instead of contradicting it; the first acceptance criterion fails for most manga records otherwise | `01-planner.md` |

## Follow-up candidates

- Show and store the covers of the metadata lookup (`01-planner.md`)
- Covers for German volumes, which the DNB does not provide (`01-planner.md`)
- Text of the Google Books key on the system settings page (`01-planner.md`)

## Next step

Plan reviewer writes `02-plan-reviewer.md` on `01-planner.md`.
