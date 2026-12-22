Role: reviewer
Commit: 8f2d7b3781f747d22f082c8bf5216935ce139799
Verdict: pass

## Scope
Head `8f2d7b3`, repair-style delta against `0dff55c`: three files (`docs/keycloak.md`, `docs/operations.md`, `tests/Tsundoku.Server.Tests/Infrastructure/PostgreSqlFixture.cs`) plus the run's handovers. It matches the implementer's handover. Assignment: the maintainer's request in `00-lead.md`; there is no plan. The entities of #15 were reviewed before and are only covered here by the test runs on 19.

`git grep` finds no `postgres:18` left except in the upgrade instructions. All three users of the test image take it from `PostgreSqlFixture.Image`.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | note | `docs/operations.md`, step 1 of the upgrade | The dump goes to `/srv/backups/tsundoku/*.dump`. The backup script of the same guide deletes every `*.dump` there after `RETENTION_DAYS=14`, so the upgrade dump disappears unannounced. The old volume is still there as a way back. | Say so in one sentence, or use a directory the script does not clean up. |
| 2 | note | `docs/keycloak.md:69` | "Keycloak 26.4 is tested with PostgreSQL 13 to 17" mixes two columns of Keycloak's table: in 26.4.7 the tested version is 17, the supported versions are 13 to 17. | "Keycloak 26.4 supports PostgreSQL 13 to 17". |
| 3 | note | `docs/keycloak.md:69-70`, last paragraph of the upgrade section in `docs/operations.md` | The upgrade section sends owners of an existing `keycloak-db` on 18 to the note first, but the note only advises on a new `keycloak-db`. It does not say that staying on 18 is possible, although Keycloak's current database guide lists 18 as tested and supported and does not list 19. | Add that an existing `keycloak-db` can stay on `postgres:18`. Depends on the maintainer's answer about the Keycloak version, which `00-lead.md` already plans to ask. |

## Previous findings
_N/A._

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 175 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: 83 client and 94 server tests passed.
- `dotnet test -c Release --no-build` with a locally started Docker daemon and `postgres:19` (19.0): server 202 passed, 9 failed. The 9 are `ContainerImageTests`; their image build fails at `dotnet restore` in the sandbox, before PostgreSQL is used.
- CI on `8f2d7b3`: *Build and test* succeeded with 83 client, 94 server and 117 integration tests passed, none skipped. 94 + 117 are the 211 server tests of the local run, so CI covers the 9 that fail locally. CodeQL succeeded.
- Documented upgrade, run with the Compose files extracted from the guides:
  - Tsundoku (`tsundoku:latest`, with this branch's migrations applied by script and 50 series rows added): `postgres:19` on the 18 volume restarts in a loop with an error; back on 18 the data is there. Dump and restore exit 0; rows, `change_sequence`, triggers, indexes and constraints are the same in number. On 19 the trigger assigns the next sequence value and the unique index rejects a duplicate. The published image starts without errors, and the way back works.
  - Keycloak 26.4.7, with `tsundoku` replaced by `keycloak` as the guide says: dump and restore exit 0, the compared row counts are unchanged, Keycloak starts on 19.0. On the way back only the database on the old volume was checked, not the start of Keycloak.
- Not run: a browser sign-in after the upgrade, and `postgres:17` for Keycloak (the implementer ran the latter).

## Follow-up candidates
- The description of pull request #71 still names PostgreSQL 18 for CI and does not mention the move to 19 or the manual upgrade. `00-lead.md` already lists the update.
