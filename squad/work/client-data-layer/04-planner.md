Role: planner
Commit: 27c0f006e2f13d99e3598d335b8075d0cf6d0b9a
Verdict: plan ready

## Goal

After #18 the client holds the whole collection (series, editions, volumes) in memory, filled from a change feed, and changes it only through commands. A change shows at once, is sent to the server, and disappears again if the server refuses it or cannot be reached. An entry that one user has deleted stays deleted, even if another user changes it later. Repeating a command never applies it twice, and other clients get the change with their next pull. No page changes visibly: the pages stay placeholders until #19 to #23 build on this layer.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Pages never call entity APIs directly, only the store and the dispatcher | The server has no entity endpoints, only `/api/sync/*`. The only client type that calls them is `SyncClient`, which components do not inject | `DataAccessConventionTests.ComponentsDoNotInjectServerAccess` |
| Sending the same command twice applies it once | `CommandLog` row written in the same transaction as the change; the transaction starts with the advisory lock | `SyncCommandApiTests.RepeatedCommandIsAppliedOnce`, `.SimultaneousRepeatedCommandIsAppliedOnce` |
| A second client sees changes after pulling the change feed | `GET /api/sync/changes`, `SyncService.PullAsync`, `CollectionStore` | `ClientSynchronizationTests.SecondClientSeesChangesAfterPull` (two real client stores against the real server), `ChangeFeedApiTests` |
| English only | All new code and documents | Review |
| Formatter, warning-free build, tests | Implementer and reviewer runs, CI | CI |
| New UI texts in `en` and `de` | No new UI text (see `Localization and configuration`) | Existing `SharedResourcesTests` |

## Approach

### Shared: contracts (`src/Tsundoku.Shared`)

`Features/Sync`:

- `SyncCommand`: abstract record with `CommandId` (`[JsonRequired]`, default `Guid.CreateVersion7()`), `required Guid EntityId`, `required long BaseVersion` (the version of the DTO the user acted on; `0` for a create). The page passes `BaseVersion`, because stamping it at dispatch would hide a change pulled while a form was open.
- Polymorphic JSON through `[JsonPolymorphic]` and one `[JsonDerivedType(typeof(X), "X without the Command suffix")]` per command. Keep the default discriminator `$type`: a discriminator named `type` collides with the `Type` property of the series commands.
- `SyncCommandsRequest { Commands }`, `SyncCommandsResponse { Results }`, `SyncCommandResult { CommandId, Status, Error? }`, `SyncChangesResponse { Series, Editions, Volumes, Cursor }`.
- `SyncCommandStatus`: `Applied`, `Duplicate`, `Conflict` (applied over a newer change), `Rejected` (not applied). `SyncCommandError`: `Invalid`, `NotFound`, `Deleted`, `AlreadyExists`, `DuplicateAniListMediaId`, `DuplicateIsbn`.
- **Enums travel as names**, as in the existing API responses. `EditionLanguage`, `VolumeStatus`, `SyncCommandStatus` and `SyncCommandError` get `[JsonConverter(typeof(JsonStringEnumConverter<T>))]`, which `SeriesType` and `PublicationStatus` already carry. The database is not affected; its enum conversion is configured separately.
- `SyncCommandValidator`: a static check that returns `Invalid` unless all of this holds:
  - IDs are not empty.
  - Required texts are present, no text exceeds its maximum length, and no text contains a NUL character. PostgreSQL cannot store NUL and would fail the command with a 500.
  - Enum values are defined. The converter rejects unknown names but still accepts any number.
  - `Number` and the volume count are not negative.
  - `ListPrice` is between 0 and 99,999,999.99 and has at most two decimals by value (`9.990` is valid, `9.999` is not). PostgreSQL would round it silently, and the client would show a price that was never stored.
  - An ISBN has exactly 13 ASCII digits.

`Rejected` extends the three results the issue names. A second series with the same AniList ID, a duplicate ISBN or a too long title can be neither applied nor called a duplicate, and would otherwise end as a `500` that a later outbox repeats forever.

`Features/Series`: `SeriesDto`, `EditionDto`, `Create/Update/DeleteSeriesCommand`, `Create/Update/DeleteEditionCommand`, `SeriesLimits`, `EditionLimits`.
`Features/Volumes`: `VolumeDto`, `Create/Update/DeleteVolumeCommand`, `SetVolumeStatusCommand`, `VolumeLimits`, `VolumeReceipt`.

- DTOs are records with `Id`, `Version`, `IsDeleted` and the domain fields including `CoverImageId`. Records give the projection `with` and value equality. Use property records, no positional parameters.
- The limits hold the maximum lengths; the configurations in `Tsundoku.Data` use them instead of their literals, so validation and columns cannot drift. The model does not change.
- `VolumeReceipt` holds the one rule both sides need: becoming `Received` sets `ReceivedAt` to now, staying `Received` keeps it, leaving `Received` clears it (section 7.1 and the documentation of `Volume.ReceivedAt`).
- Updates replace all editable fields of their entity. Not editable: `AniListMediaId`, `SeriesId`, `EditionId`, `CoverImageId` (see `Out of scope`) and, through `UpdateVolume`, the status. A new volume starts as `NotOwned`.

**Single and bulk status.** There is one `SetVolumeStatusCommand`. Bulk means several commands in one request, each with its own `CommandId`, `BaseVersion` and result. One bad volume does not block the others, and no second command type is needed. Generating volumes 1..n (#19) works the same way.

### Server (`src/Tsundoku.Server`)

`Features/Sync/SyncEndpoints.cs`, mapped in `ApiExtensions.MapTsundokuApi`; `SyncExtensions.AddTsundokuSync` registered in `Program.cs`.

- `GET /api/sync/changes?since=`: a missing `since` means 0, a non-numeric one gives 400.
- `POST /api/sync/commands`: 200 with one result per command in request order.
  - The endpoint reads the body itself, like `SetupEndpoints.CompleteAsync`: 415 without a JSON content type, otherwise `ReadFromJsonAsync` with `JsonException` and `NotSupportedException` answered by 400. With a bound parameter, a command without `$type` ends as a 500, because the serializer throws `NotSupportedException` there.
  - 400 also for a `null` body, a `null` list and a `null` entry, which deserialize without an error.
  - `$type` has to be the first property of a command, otherwise the answer is 400. The client's serializer always writes it first.
  - A 400 or 415 concerns the whole request: no command of it is executed.

`Features/Sync/ChangeFeedService.cs`:

- Returns series, editions and volumes with `ChangeSequence > since`, including tombstones (`IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter])`), untracked.
- **All three queries run in one `RepeatableRead` transaction.** With the default isolation level, a series and its volume committed between the queries would return only the volume; the cursor would pass the series, and the client would never get it.
- `Cursor` is the highest `ChangeSequence` returned, or `since` if nothing changed. No paging, as in section 9.
- `AppUser` and `CoverImage` also derive from `EntityBase` but are not in the feed: the first holds the Keycloak subject, the second the image bytes, which #17 serves separately.

`Features/Sync/SyncCommandExecutor.cs` handles the commands of a request one after another, each in its own transaction:

1. Validate; an invalid command is `Rejected` without touching the database.
2. Begin the transaction and take the advisory lock of `ChangeSequenceTrigger.LockKey` through a new helper in `Tsundoku.Data/Versioning`.
3. If `CommandLog` has the `CommandId`, return `Duplicate`.
4. Call the handler. If it rejects, roll back and write no log row.
5. Add the `CommandLog` row, save, commit.
6. Clear the change tracker, also after a rejection, so nothing leaks into the next command.

The trigger takes the same lock, but only at the first write. Taking it before the first read serializes the whole command with every other writer. The duplicate check, the version comparison and the uniqueness checks are therefore free of races, and last write wins needs no retry on `DbUpdateConcurrencyException`.

If the server fails in the middle of a request, the finished commands stay committed. Repeating the request reports them as `Duplicate`.

Handlers: `Features/Series/SeriesCommandHandler.cs`, `Features/Series/EditionCommandHandler.cs`, `Features/Volumes/VolumeCommandHandler.cs`, one method per command. The executor picks the method with a `switch` on the command type; #24 adds cases there.

| Case | Result |
|---|---|
| Entity unknown | `Rejected` / `NotFound` |
| Update or status change of a deleted entity | `Rejected` / `Deleted`, nothing changes, logged as a conflict. The deletion stands (maintainer's answer) |
| Delete of a deleted entity | `Applied`, no change |
| `BaseVersion` differs from the current version | Applied, result `Conflict`, logged |
| Create with an existing ID (also a deleted one) | `Rejected` / `AlreadyExists` |
| Create below an unknown or deleted parent | `Rejected` / `NotFound` or `Deleted` |
| AniList ID or ISBN used by another entity that is not deleted | `Rejected` / `DuplicateAniListMediaId` or `DuplicateIsbn` |

- Deleting a series removes its editions and volumes, deleting an edition removes its volumes: load the children and `Remove` each, so the interceptor tombstones them. This also frees their ISBNs (section 6.2).
- Conflicts, and changes refused because the entity is deleted, are logged as a warning with command type, `CommandId`, entity ID, base version, current version and user ID, in the `_logger.LogWarning("… {Name}", …)` style of the existing services.
- Name clash: once `Tsundoku.Server.Features.Series` exists, the simple name `Series` means that namespace, not the entity, in every namespace below `Tsundoku.Server.Features`. Use an alias such as `using SeriesEntity = Tsundoku.Data.Entities.Series;` there. Other server namespaces, such as `Tsundoku.Server.Infrastructure.*`, are not affected. A `Features/Series` folder in the server tests would have the same effect below `Tsundoku.Server.Tests.Features`.

### Client (`src/Tsundoku.Client/Features/Sync`)

| Type | Job |
|---|---|
| `SyncClient` | The two HTTP calls. An `HttpRequestException`, timeout, non-success status or unreadable body becomes "no result" |
| `CollectionStore` | What pages read: `GetSeries()`, `FindSeries(id)`, `GetEditions(seriesId)`, `FindEdition(id)`, `GetVolumes(editionId)` (by number), `FindVolume(id)`, `IsLoaded`, `event Action? Changed` |
| `CommandProjection` | Applies a command to the client's copy of the entities |
| `SyncService` | `PullAsync` and `SendAsync`, strictly one after another in call order |
| `CommandDispatcher` | What pages write with: `DispatchAsync(IReadOnlyList<SyncCommand>)` |

**Store.** It keeps the confirmed entities from the server and the list of pending commands. Pages see the confirmed entities with the pending commands applied on top; this view is rebuilt when either changes. Rolling back means removing the pending command, so no undo logic exists. M5 persists the same two parts (#38, #39).

**Dispatch:**

1. Add the commands to the pending list with the current time (`TimeProvider`); the view changes at once.
2. Send them after all earlier work in the queue.
3. `Applied`, `Duplicate` and `Conflict` mark a command as acknowledged; `Rejected` removes it.
4. Pull. A successful pull removes the commands acknowledged before it started. Removing them earlier would make the change flicker back. If the pull fails, they stay until the next successful one.
5. Return the results.

If the send gives no result, the server may still have stored all or some of the commands: the response can be lost, or the request can fail in the middle. The dispatcher therefore pulls in this case too:

- After the pull attempt it removes the commands, whether the pull succeeded or not, and returns `null`. When the pull succeeds, its changes and the removal reach the view in one step, so a stored change does not flicker.
- If the pull fails as well, the change disappears from the view. If the server did store it, it comes back with the next successful pull: after the next dispatch or a reload.
- The page may dispatch the same instances again. The `CommandId` stays the same, so a stored command returns `Duplicate`.

A pull after a send also brings the server's outcome into the store: the stored state after a conflict, and the tombstone after a change to a deleted entity.

**Projection:**

- Follows the same rules as the handlers, including cascading deletes and `VolumeReceipt`; a command for a missing entity does nothing, and neither does a create for an entity that already exists. The second case occurs whenever a pull delivers a change whose command is still pending.
- Raises `Version` by one only if the entity really changes, as the interceptor does. A second command dispatched before the first is answered then carries the right `BaseVersion`.
- Uses the dispatch time of the command, so `ReceivedAt` does not move when the view is rebuilt.

**First load.** `MainLayout.OnInitializedAsync` calls `SyncService.PullAsync` once after the culture is synchronized, if a user was loaded. Without this nothing fills the store in M1. All other triggers belong to #40. A failed pull leaves `IsLoaded` false and throws nothing.

Register `SyncClient`, `CollectionStore`, `SyncService` and `CommandDispatcher` as scoped, and `TimeProvider.System` as singleton, in `Program.cs` and in `ClientTestContext`.

## Data and migrations

- New entity `CommandLog` (`CommandId` as primary key without value generation, `AppliedAt`), `CommandLogConfiguration`, `DbSet<CommandLog> CommandLogs`, table `command_logs`.
- It is not synchronized and does not derive from `EntityBase`, so it gets no change-sequence trigger.
- Migration `AddCommandLog`.

## Localization and configuration

_None._ No component shows a new text. The pages that dispatch commands (#19 to #23) add the texts for rejected and undelivered commands. No new setting.

## Concept and documentation

- `docs/concept.md` 6.1: command execution takes the advisory lock before its first read; other code that changes series, editions or volumes in a transaction has to do the same.
- `docs/concept.md` 9, Pull: the feed contains series, editions and volumes, not users and cover images, and is read from one snapshot.
- `docs/concept.md` 9, Push: the four results; bulk changes are several commands in one request; a request is not atomic, each command is.
- `docs/concept.md` 9, Conflicts: what counts as a conflict; and as the exception to last write wins, a deletion stands: a later change to a deleted series, edition or volume is refused and logged, and nothing is restored.
- `docs/architecture.md`: new section "Client data layer" with the path of a command and of a pull. It names the types pages may use and states that a page never gets collection data through an HTTP service of its own.

## Tests

Docker is not available in the session (`docker info` fails), so the integration tests run only in CI. PostgreSQL 16 is installed in the sandbox under `/usr/lib/postgresql/16`; `PostgreSqlFixture` cannot use it, but SQL can be checked by hand there.

`tests/Tsundoku.Server.Tests`, integration (`Category=Integration`):

- `Features/Sync/SyncCommandApiTests`
  - `RepeatedCommandIsAppliedOnce`: second result `Duplicate`, `Version` raised once, one `CommandLog` row.
  - `SimultaneousRepeatedCommandIsAppliedOnce`: two parallel requests give one `Applied` and one `Duplicate`.
  - `OutdatedBaseVersionWinsAndIsLogged`: result `Conflict`, new value stored, warning in `TsundokuApplicationFactory.Logs`.
  - `RejectedCommandDoesNotAffectOthers`: valid, duplicate ISBN, valid in one request; both valid ones are stored and the rejected one has no `CommandLog` row.
  - `ChangeOfDeletedEntityIsRejectedAndLogged`: update of a series, an edition and a volume, and a status change, each after the deletion. Result `Rejected` / `Deleted`, the tombstone keeps its `Version` and values, a warning is logged, no `CommandLog` row is written.
  - `DeletingDeletedEntityChangesNothing`: result `Applied`, `Version` unchanged.
  - `EveryCommandTypeIsHandled`: one command of every type registered on `SyncCommand`; none ends in a server error, and the test fails if a registered type is missing from its list.
  - `DeletingSeriesDeletesEditionsAndVolumes`, `DeletingEditionDeletesVolumes`: tombstones, and the ISBN can be used again.
  - `StatusChangeMaintainsReceivedAt`; one test per remaining row of the result table (unknown entity, existing ID, unknown or deleted parent, duplicate AniList ID); create and update store every field; changes carry the signed-in user in `UpdatedBy`.
  - `AnonymousRequestIsRejected`: 401 for both endpoints.
  - `MalformedRequestIsRejected`: 400 for invalid JSON, a `null` body, a missing or `null` list, a `null` entry, a missing, late or unknown `$type`, a missing `CommandId` and an unknown enum name; 415 without a JSON content type. One case puts a valid command before a `null` entry and asserts that it was not executed.
- `Features/Sync/ChangeFeedApiTests`: 400 for a non-numeric `since`; only changes after the cursor; tombstones included; unchanged cursor when nothing changed; no users or cover images.
- `Features/Sync/ChangeFeedServiceTests.FeedReadsOneSnapshot`: a command interceptor commits a series with an edition and a volume after the first feed query. A pull from the returned cursor must deliver whatever the first one missed. Fails without `RepeatableRead`.
- `Features/Sync/ClientSynchronizationTests.SecondClientSeesChangesAfterPull`: two signed-in users, each with the real `SyncClient`, `CollectionStore`, `SyncService` and `CommandDispatcher`. One creates a series, an edition and volumes, changes a status and deletes a volume; the other sees exactly that after `PullAsync`. A second test, `ChangeOfVolumeDeletedByOtherClientIsUndone`: the client changing the volume gets `Rejected`, and the volume is gone from its store. The client project is available through the reference to the server project.
- `DatabaseMigrationTests`: add `command_logs:pk_command_logs` to the explicit list.

`tests/Tsundoku.Client.Tests`, unit. Add a reference to `Microsoft.Extensions.TimeProvider.Testing` for `FakeTimeProvider`; its version is already managed in `Directory.Packages.props`.

- `Features/Sync/SyncCommandSerializationTests`
  - Every non-abstract subclass of `SyncCommand` is registered and survives a round trip as `SyncCommand`.
  - `EnumsTravelAsNames`: the JSON of the DTOs, commands and results contains the names of all six enums, for example `"language":"En"` and `"status":"Received"`. A round trip alone would also pass with numbers.
- `Features/Sync/SyncCommandValidatorTests`: limits, just inside and just outside; undefined enum values; a NUL character in every text field; `ListPrice` `9.99` and `9.990` valid, `9.999` invalid.
- `Features/Volumes/VolumeReceiptTests`: the three transitions.
- `Features/Sync/CollectionStoreTests`: upserts, tombstones, order of volumes, `Changed`, `IsLoaded`.
- `Features/Sync/CommandProjectionTests`: every command type, cascades, version only raised by a real change, no effect of a create for an existing entity.
- `Features/Sync/CommandDispatcherTests`
  - Visible before the server answers; rolled back on rejection; stays visible when the pull after a successful send fails.
  - Two dispatches are sent in order; the second carries the raised version.
  - `UnreachableServerRollsBack`: send and pull fail; the change disappears and the result is `null`.
  - `StoredCommandWithLostResponseStaysVisible`: the send fails, but the pull delivers the change; the view shows it at every `Changed` event and afterwards, and the result is `null`.
  - `RepeatedFailedCommandKeepsCommandId`: dispatching the same instance again sends the same `CommandId`, and `Duplicate` counts as success.
  - `RebuildingViewKeepsReceivedAt`: with a fake clock, a volume is set to `Received` and the pull after the send fails. The clock advances and another command rebuilds the view; `ReceivedAt` still shows the time of the first dispatch.
- `Features/DataAccessConventionTests.ComponentsDoNotInjectServerAccess`: no component of the client assembly has an `[Inject]` property or constructor parameter of type `HttpClient`, `IHttpClientFactory` or `SyncClient`. It searches public and non-public properties of the component and of each base type, because `@inject` generates private properties. The test cannot see a page that uses a new HTTP service of its own; the review and the section in `docs/architecture.md` cover that.
- `Layout/MainLayoutTests`: the layout pulls once for a signed-in user, and still renders when the pull fails.

## Out of scope

- IndexedDB, durable outbox, automatic retries, sync triggers other than the first load (#38 to #40), as the issue states. Until then a change made without a connection is rolled back.
- Setting covers through commands: covers cannot be created yet (#17). The DTOs already carry `CoverImageId`.
- ISBN-13 checksum validation (#22); here only the format of 13 digits.
- Coupling the status to orders (#24) and rate limiting of the sync endpoints (#48).
- Any page using the store (#19 to #23).

## Open questions

_None._

## Notes

- #10 and #15 are closed; their code is on the branch. The issue has no comments.
- `SetVolumeStatus` accepts all four values, so a volume can be set to `Ordered` without an order. The concept does not forbid it; #24 decides about the coupling.
- `ReceivedAt` is the time the server applies the command. That is accurate while there is no outbox; for #39 see `Follow-up candidates`.
- If two users add the same series at the same time, the second creation is refused, and so are the edition and volumes sent with it. #19 opens an existing series instead, based on the store.

## Revision

This handover replaces `02-planner.md` and answers the findings of `03-plan-reviewer.md`. All seven hold. They were checked against the code and with throwaway projects outside the repository (SDK 11.0.101, PostgreSQL 16).

| # | Check | Change in the plan |
|---|---|---|
| 1 (blocking) | Confirmed: `SeriesType`, `PublicationStatus`, `AniListMediaFormat` and `SetupError` carry the string converter, `EditionLanguage` and `VolumeStatus` do not | All enums of the contract travel as names; `EnumsTravelAsNames` asserts them. The wrong note is gone |
| 2 | Confirmed: with a bound parameter, a missing or late `$type` gives 500, and a `null` list and a `null` entry reach the endpoint. Reading the body in the endpoint gives 400 for all of them | The endpoint reads the body itself; `MalformedRequestIsRejected` lists the cases |
| 3 | Confirmed: `9.999` is stored as `10.00`, and a NUL character is an error in PostgreSQL. A NUL character passes the JSON reader; an unpaired surrogate does not (400) and needs no rule | Both are `Invalid`, with validator tests |
| 4 | Confirmed by reading: no pull followed a failed send, although finished commands stay stored | The dispatcher pulls after a failed send too; `StoredCommandWithLostResponseStaysVisible` |
| 5 | Confirmed: `@inject` generates a private property | The test includes non-public properties and those of base types; its remaining gap is stated |
| 6 | Confirmed: no test covered it, and the client tests do not reference the fake clock | `RebuildingViewKeepsReceivedAt` and the package reference |
| 7 | Confirmed by compiling: the clash occurs below `Features`, not in `Infrastructure` | The scope of the alias is corrected |

Own addition: the projection ignores a create for an entity that already exists. The pull after a failed send makes this case regular, and it already applied to acknowledged commands.

The maintainer's answer to Q1 (the deletion stands, `00-lead.md`) is unchanged: result table, logging, concept change for section 9, and the tests `ChangeOfDeletedEntityIsRejectedAndLogged`, `DeletingDeletedEntityChangesNothing` and `ChangeOfVolumeDeletedByOtherClientIsUndone`.

## Follow-up candidates

- #39: commands sent long after they were issued need the time of the action, otherwise `ReceivedAt` shows the time of the upload. An optional time on `SetVolumeStatusCommand` is enough.
- #38: after a restore from a backup, the change sequence of the server can be below a cursor persisted by a client, which then misses changes. In M1 a reload clears the in-memory cursor.
