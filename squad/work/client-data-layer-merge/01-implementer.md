Role: implementer
Commit: fc7a25f
Verdict: done

Merge of `origin/main` (d375173) into the branch: 121b367 is the merge commit (parents 8acaac5 and d375173), fc7a25f the adjustments outside the conflicted files.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `docs/concept.md` | Conflict in section 9. *Pull* and *Conflicts* are the branch's text, *Push* contains the branch's statements (four results, bulk, atomicity) and `main`'s (image data is not part of a command). *Pull* now links to section 6.2 for the image data. | Both sides kept |
| `docs/architecture.md` | Conflict: both added text after *AniList*. Order is now the rest of *AniList*, *Covers* (`main`), *Client data layer* (branch). Added: a command handler must not download a cover, because `SyncCommandExecutor` already holds the lock; the feed carries only `CoverImageId`, an `<img>` element loads the image. | Both sides kept, interaction |
| `src/Tsundoku.Server/Infrastructure/Api/ApiExtensions.cs` | Conflict: `MapCoverEndpoints` and `MapSyncEndpoints` are both called. | Both sides kept |
| `src/Tsundoku.Server/Features/Covers/CoverImageService.cs` | Remark of `AddFromUrlAsync`: handlers of synchronization commands must not call it. No behavior change. | Interaction |
| `tests/.../Sync/SyncCommandApiTests.cs`, `tests/.../Sync/CommandProjectionTests.cs` | One new test each, see *Tests*. | Interaction |

Read for interactions without finding anything to change: `Program.cs` (both registrations present), the anti-CSRF exception (only `GET` below the two cover paths, so the sync endpoints still need the header), the cover upload and the change sequence lock, the exclusion of cover images from the feed, `docs/operations.md`. `main` brought no migration and changed only comments in `CoverImage`.

## Deviations from the plan
There is no plan in this round.

The merged concept describes the following, which the branch does not do and which was not built:

- Sections 6.2 and 9: a cover is assigned to a series or volume by a command that refers to its ID. No command has a cover field; `CoverImageId` is only read (feed and DTOs).
- Sections 6.2 and 8.1: creating a series from an AniList search result takes the cover from the cache of the search covers. `CreateSeriesCommand` has no reference to such a cover and `SeriesCommandHandler.CreateAsync` leaves `CoverImageId` empty. `AddFromUrlAsync` has to run before the transaction starts, while the handlers run inside it, so this cannot simply be added to the handler.
- Section 9: the outbox uploads a cover before the command. There is no outbox yet (#39).

The scope of #18 names neither covers nor these steps. #19 (cover from AniList) and #22 (cover upload) do.

## Tests
- New, integration: `SyncCommandApiTests.CommandsKeepAssignedCovers` uploads covers through `PUT /api/covers/{id}`, assigns them in the database, and checks that the feed returns their IDs and that update and status commands keep them.
- New, unit: `CommandProjectionTests.ChangesKeepCover` checks the same for the optimistic changes in the client.
- Both passed on their first run; they pin existing behavior and reproduce no bug.

## Checks run
- `dotnet tool run reihitsu-format --force -- <changed paths>`: `Formatted 0 of 58 file(s).`
- `dotnet tool run reihitsu-format --check`: `0 of 288 file(s) need formatting.`
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`; also with `--no-incremental` in the copy described below.
- `dotnet test -c Release --filter "Category!=Integration"`: client 158 passed, server 225 passed, none failed or skipped.
- Integration tests: Docker is not available. They ran in a copy of the working tree outside the repository, whose `PostgreSqlFixture` was changed to use a temporary local PostgreSQL 16 server instead of a container (the fixture's image is PostgreSQL 19). Filter `Category=Integration`, without `PostgreSqlContainerTests` and `ContainerImageTests`: 152 passed, none failed or skipped, including all cover and sync tests. The copy and the server are removed; nothing of it is committed.
- Not run: `PostgreSqlContainerTests` (1 test) and `ContainerImageTests` (9 cases), which need Docker, and any test against PostgreSQL 19. CI runs them.

## Repairs
_N/A._ The round was started by the merge conflict, not by review findings.

## Follow-up candidates
- #19 and #22 do not mention that the commands need a way to assign a cover (a cover ID, and for #19 a reference to the AniList cover). A command that refers to a cover ID not stored would violate the foreign key when it is saved; #75 describes this only for refused uploads in the outbox.
