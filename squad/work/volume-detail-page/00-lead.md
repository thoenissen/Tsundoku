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

## Follow-up candidates

None yet.

## Next step

Planner writes `01-planner.md`.
