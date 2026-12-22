Role: reviewer
Commit: 25f440ec81094caad6da50186accd797c80bd6ef
Verdict: pass

## Scope
Issue #18. Head 25f440e; delta review of everything since 9876047, which was reviewed before. This covers the merge commit 121b367 (parents 8acaac5 and d375173, the current `origin/main`) against both parents, fc7a25f, and the interaction of the two changes. The code of #18 that the merge left untouched was read where covers reach it, not reviewed again. There is no plan in this round.

The checkout and the diff match `01-implementer.md`:

- Four files were changed by both sides since the merge base 5096442: `docs/architecture.md`, `docs/concept.md`, `ApiExtensions.cs`, `Program.cs`. The combined diff of 121b367 shows no statement or registration lost from either side.
- Every file only `main` changed equals d375173, except the remark in `CoverImageService.cs`. Every file only the branch changed equals 9876047, except the two test files with one new test each. Nothing else was changed outside `squad/work/`.

Interactions read, without a defect:

- Routing and protection: both endpoint groups are mapped below the group that requires authorization. The exception from the anti-CSRF header covers only `GET` below `/api/covers/` and `/api/anilist/covers/`, so both sync endpoints still need the header.
- Lock and cursor: a cover upload saves one row and starts no command transaction. Its change sequence leaves a gap between those of the feed; the feed selects by `ChangeSequence > since`, so it skips nothing.
- Feed: it carries `CoverImageId` and no image data. The update and status handlers and `CommandProjection` leave `CoverImageId` as it is.
- Remark on `AddFromUrlAsync` and the matching sentence in `docs/architecture.md`: correct, `SyncCommandExecutor` takes the lock before it calls a handler.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings
_N/A._ No finding was open when this round started.

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 288 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 158 passed, server 225 passed, none failed or skipped.
- Integration tests: Docker is not available. They ran in an export of 25f440e outside the repository, whose `PostgreSqlFixture` was changed to use a temporary local PostgreSQL 16 server. Filter `Category=Integration`, without `PostgreSqlContainerTests` and `ContainerImageTests`: 152 passed, none failed or skipped.
- Effectiveness of the two new tests, in the same export, one mutation at a time: clearing `CoverImageId` in the projection of `UpdateSeries`, `UpdateVolume` and `SetVolumeStatus` failed `ChangesKeepCover` each time. Clearing it in the three matching server handlers, and in `SyncDtoMapper` for volumes, failed `CommandsKeepAssignedCovers` each time. Without a mutation the latter passed again.
- Not run: `PostgreSqlContainerTests` and `ContainerImageTests`, which need Docker, and any test against PostgreSQL 19, the version of the fixture. CI has to run them on the merged head.
- The export and the server are removed; the working tree is clean.

## Follow-up candidates
- Confirmed from `01-implementer.md`: no command can assign a cover, although concept 6.2, 8.1 and 9 describe it, and neither #19 nor #22 says that the commands need this. The scope of #18 does not name it. Facts for whoever takes it up:
  - A command with an unknown cover ID would violate the foreign key while saving. `SyncCommandExecutor` does not catch that, so the request would end with 500 and the commands after it would not run (read, not run).
  - An image added with `AddFromUrlAsync` before `SyncCommandExecutor.ExecuteAsync` shares its context. The first command that reaches `SaveChanges` stores it; if a valid command before that ends as `Rejected` or `Duplicate`, `ChangeTracker.Clear()` discards it (read, not run).
