Role: implementer
Commit: aabcd4665fed91bef3a5d20c61977a01a070d531
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `docs/operations.md` | Upgrade section: retention of the dump; Keycloak's database can stay on 18 | Notes 1 and 3 |
| `docs/keycloak.md` | Supported versions of Keycloak 26.4; an existing database can stay on 18 | Notes 2 and 3 |

`keycloak-db` in the example stays on `postgres:19`, as the maintainer answered.

## Deviations from the plan
_None._

## Tests
None; documentation only.

## Checks run
- `reihitsu-format --check`: 0 of 175 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: 83 client and 94 server tests passed.
- Integration tests were not run again: no code changed since the CI run on `8f2d7b3`.

## Repairs
1. `fixed`: step 1 says that the backup script deletes the dump after the retention period, and to copy it elsewhere to keep it longer.
2. `fixed`: "Keycloak 26.4 supports PostgreSQL 13 to 17".
3. `fixed`: both guides say that an existing `keycloak-db` can stay on `postgres:18`. The Keycloak guide adds that Keycloak supports 18 from version 26.5 on: `docs/guides/server/db.adoc` lists 18.x at tag 26.5.0 but not at 26.4.7, the last 26.4 version checked.

## Follow-up candidates
_None._
