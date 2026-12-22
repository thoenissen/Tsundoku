Role: reviewer
Commit: c7272d6d07142323e9f92f255a952ddb35b5b331
Verdict: pass

## Scope
Head `c7272d6`, repair delta against `af51d02`: `docs/keycloak.md`, `docs/operations.md` and `03-implementer.md`. It matches the implementer's handover and did not grow beyond the three findings. No code, test or Compose example changed; the entities of #15 and the move to 19 were reviewed before.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 4 | note | `docs/operations.md:202` | "Copy it to another directory" also fits a subdirectory of `/srv/backups/tsundoku`. The `find` of the backup script has no depth limit, so it deletes a `*.dump` there as well (tried with a 20-day-old file in a subdirectory). | "Copy it to a directory outside `/srv/backups/tsundoku`". |

## Previous findings
- #1: closed. Step 1 names the deletion, and it matches the script: `*.dump` older than `RETENTION_DAYS`. #4 is a remaining detail of the wording.
- #2: closed. Keycloak's `docs/guides/server/db.adoc` lists 13.x to 17.x at tags 26.4.0 and 26.4.7. The image tag `26.4` of the example has the same digest as `26.4.7` on quay.io. Source tags from 26.4.10 on that were checked (10, 12, 15, 19) no longer list 13, but quay.io lists no 26.4 image after 26.4.7.
- #3: closed. Both guides say that an existing `keycloak-db` can stay on `postgres:18`. "From version 26.5 on" is right: 18.x is listed at 26.5.0 and 26.5.7, and at none of the 26.4 tags checked up to 26.4.19. The current database guide on keycloak.org lists 14.x to 18.x, so the statement that 19 is not listed holds too.

The links used in the changed lines (`#backup-script`, `#upgrading-postgresql-from-18-to-19`, `keycloak.md#containers`) point at existing headings.

## Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 175 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: 83 client and 94 server tests passed.
- Integration tests did not run locally, because no Docker daemon was running. CI on `c7272d6`, *Build and test*: succeeded, with 83 client, 94 server and 117 integration tests passed, none skipped.
- CodeQL on `c7272d6`: the JavaScript analysis succeeded; the C# analysis was still running when this was written.
- The documented upgrade was not run again; its commands did not change since `02-reviewer.md`.

## Follow-up candidates
_None._
