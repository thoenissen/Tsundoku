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
| A result is cached for 30 days only when `HasFailures` is not set; otherwise it is not cached. There is no 1-hour lifetime. Tests, concept and documentation follow this. `429` joins the failure cases of the chain test | The DNB answers sporadic `429`; a poorer result must not hide the DNB, and one lifetime is simpler | `02-plan-reviewer.md` note 1, overrides `01-planner.md` |
| With the number in the subtitle, the text in front of it stays part of the series: `<title>: <text>`, separators trimmed; only the title when there is no such text. Both subtitle recordings assert the series | A spin-off must not become a volume of the main series | `02-plan-reviewer.md` note 2, overrides `01-planner.md` |
| A DNB ISBN that covers several volumes returns no release date; the publisher is returned only when all its records agree | No single volume's data is right for a set | `02-plan-reviewer.md` note 3 |
| An entry of Google Books or Open Library without a title is no result | `Title` is required; same rule as for the DNB | `02-plan-reviewer.md` note 4 |
| `Box` directly before a marked single number belongs to the series name | `Blue Box` is a real series; the title alone cannot tell it from a box, and #37 lets the user confirm the proposal | `04-reviewer.md` finding 1, `05-implementer.md`, overrides `01-planner.md` |

## Follow-up candidates

- Show and store the covers of the metadata lookup (`01-planner.md`)
- Covers for German volumes, which the DNB does not provide (`01-planner.md`)
- Text of the Google Books key on the system settings page (`01-planner.md`)

## Next step

Repair round 2 for the notes 4 and 5 of `06-reviewer.md`: the implementer writes `07-implementer.md`, then a fresh reviewer writes `08-reviewer.md`. In parallel the maintainer is asked about the three follow-up candidates; no answer yet.
