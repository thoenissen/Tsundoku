Role: lead
Commit: 50a52175da9ec038e5ad6c229710d2ffad4f72c5
Verdict: running

## Issues

### #22 Volume detail page

- Depends on #21 (closed).
- Maintainer comment: no command can assign a cover yet, `CoverImageId` is read-only for clients. The volume commands need an extension so that a command can refer to the ID of an image uploaded with `PUT /api/covers/{id}`. A command that refers to a cover ID the server has not stored must be answered with `Rejected`; without the check the foreign key would fail on save and end the request with a `500` (found by reading, not run).

## Maintainer answers

1. Can the cover of a volume be removed? Yes, as recommended in `01-planner.md`.
2. When is a chosen cover saved? Immediately after the file is chosen, as recommended in `01-planner.md`.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Work on `claude/determined-hawking-7yhm2r` | The session designates this branch | Lead |
| Read issues with `gh api repos/thoenissen/tsundoku/issues/<N>` and `/comments` | GraphQL-based `gh issue view` is refused in this environment | Lead |
| Separate `SetVolumeCoverCommand` instead of a cover on `UpdateVolumeCommand` | An update replaces every value it carries; same reasoning as #78 | `01-planner.md` |
| Extract `CollectionPage` from `SeriesDetailPage`, `SeriesDetailPageTests` unmodified | Avoids duplicating the retry and lock logic | `01-planner.md` |
| Route the blocking finding and both notes of `03-plan-reviewer.md` to the planner (revision 1 of 2) | The finding follows from maintainer answer 2; the notes concern whether the tests prove what they claim | `03-plan-reviewer.md` |
| Route finding 4 (cancelled file chooser) to the planner (revision 2 of 2) | Reproduced by the plan reviewer; the user would see an error for a cancel | `05-plan-reviewer.md` |
| Finding 5 (a failure after leaving the page is not reported) changes nothing in the plan; name it under `Review notes` in the pull request | Matches every other change today; the maintainer could overrule it | `05-plan-reviewer.md` |
| Accept the four internal deviations of the implementer | Internal, no conflict with the issue or the concept; the reviewer checks them | `08-implementer.md` |
| Repair round 1 of 3 takes finding 7 and the notes 8, 9 and 10 | The notes are small test gaps in the code this change adds or moves | `09-reviewer.md` |

## Follow-up candidates

- Scale down cover photos above 5 MB in the browser (`01-planner.md`): `issue #85`.

## Next step

The review passed (`11-reviewer.md`, `ccf1a13`). Waits for the maintainer's decision on the follow-up candidate; then delete `squad/work/volume-detail-page/` and open the pull request.
