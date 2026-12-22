Role: reviewer
Commit: d4a1ad1c3c1cd61dbed6ef52be0c1cbf15ac4d84
Verdict: pass

## Scope

Repair delta `d220c47..d4a1ad1` and the code it reaches; base `origin/main` (`5096442`, also the merge base). The range matches `08-implementer.md`: two production files, two extended test files, two new test files. The repair did not grow beyond its three notes.

## Findings

No blocking finding.

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 14 | note | `src/Tsundoku.Server/Features/Sync/SyncEndpoints.cs`, `catch (InvalidOperationException)` | The catch also covers errors in the command contract itself. With two properties of a command mapped to the same JSON name, every request gets 415, even the body `{`, and the catch logs nothing. Today only an unknown charset reaches it in the requests I tried, and the sync tests fail for such a contract, so it is unlikely to be released | Optional: log the exception, or check the charset before reading the body |

## Previous findings

- #11: `closed`. An unknown charset gives 415 and no command is executed. With the catch disabled, `MalformedRequestIsRejected` fails with 500.
- #12: `closed`. With `ChangeTracker.Clear()` removed, `CommandSeesChangeCommittedAfterPreviousCommand` fails with `DbUpdateConcurrencyException`, as `08-implementer.md` states. This corrects the expectation in `07-reviewer.md`, which was a silently missed change.
- #13: `closed`. A create with the ID 0 or -1 is `Invalid`. Without the check, two cases of `AniListMediaIdIsChecked` fail; with `> 1` instead of `> 0`, the case for 1 fails. No other command carries the ID.

## Criteria

The repair changes no result in the criteria table of `07-reviewer.md`. No test was weakened: `MalformedRequestIsRejected` only gained a case, and its other cases still send `utf-8`. The concept and `docs/architecture.md` need no change; concept section 9 already names an invalid value as a reason for `Rejected`.

## Checks run

In the repository, on the reviewed commit:

- `dotnet tool run reihitsu-format --check`: `0 of 267 file(s) need formatting`, exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 157 passed, server 135 passed, none failed or skipped.

Docker is not available, so the integration tests ran in a temporary copy outside the repository, with `PostgreSqlFixture` pointed at a local PostgreSQL 16 instead of `postgres:19` and the analyzers switched off:

- `Category=Integration`: 138 passed, 10 failed. One of the 138 is my own probe, so 137 are tests of the branch. The 10 need Docker themselves (9 `ContainerImageTests`, `PostgreSqlContainerTests.ContainerExecutesQueries`) and did not run on this change; CI has to run them, and all others against PostgreSQL 19.
- 17 more malformed or unusual bodies, among them unpaired surrogates in the type, an ID, an enum and property names: all malformed ones give 400, none reaches the new catch.
- Charsets: `utf-8`, `us-ascii` and `iso-8859-1` give 200 for an ASCII body. A UTF-8 body declared as `utf-16` gives 400. `utf8`, `utf-7`, `windows-1252` and the quoted form `"utf-8"` give 415. The quoted form is valid HTTP; by reading, it ended as a 500 before the repair. The own client sends it unquoted.

The copy, the database and its processes are removed.

## Follow-up candidates

None beyond those already recorded in `00-lead.md`.
