Role: lead
Commit: 0dff55c4d333d668cb17f125d02516d0ce68dc0b
Verdict: running

## Issues
- #15 Series, Edition and Volume entities. Implemented; pull request #71 is open and its CI is green on `postgres:18`. This is a later change the maintainer asked for in the chat.

## Maintainer answers
- The project moves from PostgreSQL 18 to PostgreSQL 19 now, in the tests and in the documentation.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The change goes into pull request #71 | `squad/lead.md` section 7 handles a later change like a repair round | `squad/lead.md` |

Facts: `postgres:19` and `19.0` are published on Docker Hub. `git grep` finds `postgres:18` in `docs/keycloak.md`, `docs/operations.md` and `tests/Tsundoku.Server.Tests/Infrastructure/PostgreSqlFixture.cs`.

## Follow-up candidates
None yet.

## Next step
The implementer makes the change and writes `01-implementer.md`; then the reviewer writes `02-reviewer.md`.
