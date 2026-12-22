Role: implementer
Commit: 9495090a2838ab91451dbde570c39c52981fcee2
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Server.Tests/Infrastructure/PostgreSqlFixture.cs` | Image `postgres:19`; every integration test takes the image from this constant | Tests on 19 |
| `docs/operations.md` | Example image `postgres:19`; new section *Upgrading PostgreSQL from 18 to 19* | Documentation on 19, existing installations |
| `docs/keycloak.md` | Example image `postgres:19`; notes on Keycloak's supported versions and on existing `postgres:18` volumes | Documentation on 19, existing installations |

`docs/concept.md` says "current major version" and needs no change. The volume mount `/var/lib/postgresql`, the health checks and the backup and restore commands still hold for 19.

## Deviations from the plan
There is no plan. For the lead to weigh: **Keycloak does not list PostgreSQL 19 as supported.** Its database guide names 13 to 17 for the documented Keycloak 26.4, and the `main` branch's `pom.xml` still has 18 as the tested version. `postgres:18` was therefore already outside the list for 26.4. The assignment covers every place that names the version, so `keycloak-db` moved to 19 as well, with a note that says this and names `postgres:17` as the supported alternative. Keeping Keycloak on a supported version instead is a maintainer decision.

## Tests
No new tests; the existing integration tests now run on 19.

## Checks run
- `reihitsu-format --check`: 0 of 175 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --filter "Category!=Integration"`: 83 client and 94 server tests passed.
- `dotnet test -c Release` with a locally started Docker daemon and `postgres:19` (19.0): client 83 passed; server 202 passed, 9 failed. All 9 are `ContainerImageTests`: their fixture could not build the image because `dotnet restore` failed inside the build container, where HTTPS to nuget.org does not trust the sandbox proxy's certificate. They never reached PostgreSQL; CI has to confirm them.
- Upgrade rehearsal with the Compose files of the guides, the published `tsundoku:latest` (`main`, so without the new collection tables) and Keycloak 26.4.7:
  - `postgres:19` on the 18 volume: the container logs an error and restarts in a loop; back on `postgres:18` the data is there.
  - The documented steps for both databases: dump and restore exit 0, the compared row counts and the `change_sequence` value are unchanged, both applications start on 19.0.
  - The way back to the old volume works for Tsundoku.
  - Keycloak 26.4.7 starts on `postgres:17` with the volume at `/var/lib/postgresql/data`.
  - Not tested: a sign-in through the browser after the upgrade.

## Repairs
_N/A._

## Follow-up candidates
- The description of pull request #71 says that its CI is the first run on PostgreSQL 18, and does not mention the move to 19 or the manual upgrade. The lead has to update it.
