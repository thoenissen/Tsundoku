Role: lead
Commit: 50a52175da9ec038e5ad6c229710d2ffad4f72c5
Verdict: running

## Issues

### #22 Volume detail page

- Depends on #21 (closed).
- Maintainer comment: no command can assign a cover yet, `CoverImageId` is read-only for clients. The volume commands need an extension so that a command can refer to the ID of an image uploaded with `PUT /api/covers/{id}`. A command that refers to a cover ID the server has not stored must be answered with `Rejected`; without the check the foreign key would fail on save and end the request with a `500` (found by reading, not run).

## Maintainer answers

None yet.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Work on `claude/determined-hawking-7yhm2r` | The session designates this branch | Lead |
| Read issues with `gh api repos/thoenissen/tsundoku/issues/<N>` and `/comments` | GraphQL-based `gh issue view` is refused in this environment | Lead |
| Separate `SetVolumeCoverCommand` instead of a cover on `UpdateVolumeCommand` | An update replaces every value it carries; same reasoning as #78 | `01-planner.md` |
| Extract `CollectionPage` from `SeriesDetailPage`, `SeriesDetailPageTests` unmodified | Avoids duplicating the retry and lock logic | `01-planner.md` |

## Follow-up candidates

- Scale down cover photos above 5 MB in the browser (`01-planner.md`); undecided.

## Next step

Waits for the maintainer's answers to the two open questions in `01-planner.md` (can a cover be removed; when is a chosen cover saved). Then the plan reviewer runs.
