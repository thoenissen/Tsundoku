Role: planner
Commit: 69fdc02
Verdict: plan ready

## Goal
After a reload without a connection, the user still sees the whole collection and can move through the app; today the app only says that the server cannot be reached. With a connection, the collection appears from the device first and is then brought up to date. Signing out removes the collection and the account data from the device; it needs a connection, so it is disabled while offline. After the server was restored from a backup, every device notices it at its next pull and loads the collection again, so it neither misses changes nor keeps entries the server no longer has.

## Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| After a reload in airplane mode the collection is fully visible | `local-store.js` and `LocalStore` persist every pull and the signed-in user; `AccountService` falls back to the stored user when the server cannot be reached; `SyncService` fills the store from IndexedDB before its first request | `AccountServiceTests`, `SyncServiceTests`, `MainLayoutTests` (see [Tests](#tests)); Chromium check, steps 1 to 3 |
| Logout removes all local data | `SignOutForm` clears IndexedDB and the cached culture before it posts the form, in both places that offer the sign-out | `SignOutFormTests`, `LocalStoreTests.NothingIsSavedAfterClear`, `LocalStoreTests.ClearWaitsForRunningSave`; Chromium check, steps 5 and 7 |
| Issue comment: a restored server is detected and the collection is loaded again from the start | `ChangeFeedService` compares the database the cursor belongs to and the position of its sequence, and answers with the complete collection; `CollectionStore` and `local-store.js` replace their content | `ChangeFeedServiceTests`, `ChangeFeedApiTests` (integration), `CollectionStoreTests`; Chromium check, step 4 |
| English only; formatter, build, tests | Repository rules | CI commands of `AGENTS.md` |
| New UI texts in `en` and `de` | No new text; `Common.OnlineOnly` is reused | `SharedResourcesTests` (existing) |

## Approach

### 1. Detecting a restore (server and contract)
The sequence alone is not enough. `since > last_value` only holds until the restored server has counted past the cursor; a device that pulls later misses changes without notice. The documented restore (`docs/operations.md`) always creates a new database, so the database itself identifies the history:

- **Identity:** `(SELECT system_identifier FROM pg_control_system())::text || '-' || (SELECT oid FROM pg_database WHERE datname = current_database())::text`. The OID changes with `dropdb`/`createdb` in the same cluster, the system identifier with a new cluster (major upgrade), where the OID could repeat. It survives restarts of the server and the database. It is not stored in a table, because a backup would contain it.
- **Position:** `SELECT last_value FROM change_sequence`. It catches the case the identity cannot see, a data directory or virtual machine set back to an earlier snapshot, as long as the sequence is below the cursor.
- Checked on a local PostgreSQL 16 with a role without superuser rights: both queries are permitted; after `pg_dump -Fc`, `dropdb`, `createdb`, `pg_restore` the OID changed (16385 to 16387), the system identifier did not, `last_value` fell from 10 to the 5 of the backup, and a restart changed neither. CI proves it on `postgres:19`.

Changes:
- `src/Tsundoku.Data/Versioning/ChangeHistoryPosition.cs` (new; `DatabaseId`, `LastSequence`) and a method `GetChangeHistoryPositionAsync` on `ChangeSequenceDatabaseFacadeExtensions`, which reads both values with one `SqlQuery`.
- `ChangeFeedService.GetChangesAsync(long since, string? databaseId, CancellationToken)`: reads the position as the first query of the existing transaction, because it decides the `since` of all others. The existing test of the snapshot has to be adapted to this (see [Tests](#tests)). If `databaseId` is given and differs, or `since > LastSequence`, it continues with `since = 0`.
- `SyncEndpoints`: optional query parameter `database`. Without it only the position is checked. This keeps an app version that is still cached by a service worker working as today, and leaves existing tests unchanged.
- `SyncChangesResponse`: `required string DatabaseId`, and `required bool IsComplete`, true whenever the effective `since` was 0.

The server decides instead of the client, so a restore costs one request and the rule is tested against a real database.

### 2. IndexedDB module
`src/Tsundoku.Client/wwwroot/js/local-store.js` (new ES module, imported like `scan-feedback.js`; the service worker already precaches `.js`). Database `tsundoku`, version 1:

- one object store per list of `SyncChangesResponse`, named like its JSON property (`series`, `editions`, `volumes`, `orders`, `orderItems`, `readingProgress`, `volumeReadOverrides`, `unresolvedScans`, `users`), key path `id`;
- `metadata` with the keys `collection` (`cursor`, `databaseId`, `timeZone`, `format`) and `user` (`CurrentUserResponse`). Cursor and entities are always written in one transaction.

Functions: `loadCollection()`, `saveChanges(changes, since, format)`, `loadUser()`, `saveUser(user)`, `clear()`.

- **`saveChanges` with a complete response** empties the entity stores and writes everything.
- **`saveChanges` with a partial response** writes only if the stored `databaseId` and `format` are the same and `since <= stored cursor <= changes.cursor`; otherwise it does nothing. Two tabs share the database but have their own cursors: without the check, a tab could advance the stored cursor past changes it never wrote, and they would be missing for good. A skipped write is harmless, because the stored state stays consistent and the next start pulls the rest. The decision is one small function without access to IndexedDB, `canApply(stored, changes, since, format)`, which `saveChanges` calls inside its transaction. It stays in JavaScript, because reading the stored cursor and writing must be one transaction.
- **`clear`** empties all stores in one transaction. It does not delete the database, because another open tab would block that.
- **Connection:** closed on `versionchange`; `blocked` and errors reject, so a start never waits forever for another tab.

### 3. C# wrapper
`src/Tsundoku.Client/Features/Sync/LocalStore.cs` (new, scoped, registered in `Program.cs` and `ClientTestContext`), constants for path and functions as in `ScanFeedback`:

```csharp
Task<SyncChangesResponse?> LoadCollectionAsync();           // IsComplete = true; null without stored data
Task SaveChangesAsync(SyncChangesResponse changes, long since);
Task<CurrentUserResponse?> LoadUserAsync();
Task SaveUserAsync(CurrentUserResponse user);
Task ClearAsync();
```

- The stored collection has the shape of a change feed, so the store takes it over through the same `ApplyChanges`.
- It catches `JSException` everywhere (IndexedDB not available, quota exceeded, unreadable content). The app then works as today, from memory. JS interop also reports content it cannot deserialize as `JSException`, so no other exception type is needed.
- **Order of writes:** the two saves and `ClearAsync` run one after another, each waiting for the one before (same pattern as `SyncService.RunInOrderAsync`). `ClearAsync` first sets a flag, then waits for a save that is already running, then clears. A save checks the flag after its own wait and does nothing once it is set. So neither a running save nor a pull that ends later can write the collection back before the page is left. A failed save does not stop the clearing.
- **Format:** `typeof(SyncChangesResponse).Module.ModuleVersionId`. A later version may change a DTO; entities stored before would keep their old content until they change on the server. If the stored format differs, `LoadCollectionAsync` returns the data with cursor 0, so the next pull is complete and replaces it. This needs no version number somebody has to remember, and costs one full load per app update (today every reload is one).
- **What the format does not guarantee:** data of another version stays visible offline only while the new version can still read it. Almost all properties of the DTOs are `required`, so a new `required` property makes the stored collection unreadable. It then counts as not stored (`null`): with a connection the next pull is complete and replaces it; without one, the pages report that the collection could not be loaded. The stored user has no format, because every successful `GET /api/account/me` replaces it. If it cannot be read, the app offline reports that the server cannot be reached, as today. This only affects a start offline right after an update, and ends with the next connection.
- **Alternative rejected:** a rule that later properties must not be `required` would keep old data readable, but every DTO change would have to remember it, against the existing style of the DTOs and without a check that fails.

### 4. Client data layer
- `CollectionStore`: new property `DatabaseId`; `ApplyChanges` replaces the confirmed entities instead of merging when `IsComplete` is set. Pending commands stay on top. Update the documentation comments of `IsLoaded`, `HasLoadFailed` and the class: `IsLoaded` is also true after loading from the device, so a failed pull then leaves the collection visible and `HasLoadFailed` false.
- `SyncClient.GetChangesAsync(long since, string? databaseId)` adds `&database=` (escaped) when it is known.
- `SyncService` gets `LocalStore`. Inside `RunInOrderAsync`, before the first request, it loads the stored collection once and applies it. After a successful pull it applies the changes first and then saves them with the `since` of the request. Loading here instead of in `MainLayout` keeps one order for every caller that may pull first.

### 5. Signed-in user without a connection
Every page needs a user, and `GET /api/account/me` fails offline. `AccountService` gets `LocalStore`:
- `Authenticated`: saves the user.
- `Unavailable`: returns the stored user as `Authenticated` if there is one; otherwise `Unavailable` as today. This also covers a server that is restarting.
- `Unauthenticated` and `SetupRequired`: unchanged, and the local data stays (concept 9, expired session).
- It also treats a timeout (`OperationCanceledException`) and an unreadable body (`JsonException`) as `Unavailable`. Both currently end as an unhandled error, and poor reception is the case this issue is for.

`MainLayout`, `ServerAuthenticationStateProvider` and `VolumeDetailPage` need no change.

### 6. Signing out
The sign-out exists twice (`MainLayout.razor`, `SettingsPage.razor`). Both use a new component `Features/Account/SignOutForm.razor(.cs)` with a parameter for the icon-only variant; class names, `method`, `action` and the appearance while online stay. On submit (`preventDefault`) it calls `LocalStore.ClearAsync`, then the new `CultureService.ForgetAsync` (removes `tsundoku.culture`), then posts the form through a small function in `app.js` (`form.submit()`), since navigation cannot send a `POST`. A failure while clearing never prevents the sign-out. A second tap while this runs does nothing.

**Offline (answer of the maintainer):** while `ConnectivityService.IsOnline` is false, the button is disabled and nothing is cleared. The settings page shows `Common.OnlineOnly` next to the button; the icon button in the app bar uses it as its title and keeps `Account.SignOut` as its `aria-label`. The button is also **visibly** disabled. The settings page already is, through `.button:disabled`. `app.css` gets the missing rule `.icon-button:disabled` after `.icon-button:hover`: `opacity: 0.6` and `cursor: default` like the other disabled controls, and `background: transparent`, which removes the hover effect. Phones show no title, so there the appearance in the app bar says that the sign-out is not available, and the settings page says why.

The submit handler checks the state as well, because the connection can be lost before the button is rendered as disabled. The component observes `Changed` and unsubscribes on disposal.

`SignOutForm` is the only component that injects `LocalStore`. Any other would read the collection past the `CollectionStore`, so `DataAccessConventionTests` forbids it.

## Data and migrations
_None_ on the server. IndexedDB version 1 on the client.

## Localization and configuration
_None._ `Common.OnlineOnly` and `Account.SignOut` exist in `en` and `de`.

## Concept and documentation
- `docs/concept.md` 9:
  - *Local store:* what is stored, including the signed-in user; the app starts from it without a connection; signing out removes it, an expired session does not; signing out needs a connection, because only the server can end the session, and is disabled while offline.
  - *Online-only features:* add the sign-out to the list.
  - *Pull:* the parameter `database`, `DatabaseId` and `IsComplete`, both detection rules, and the remaining gap: a server set back to a snapshot of its data directory is only noticed while its sequence is below the cursor.
- `docs/architecture.md`:
  - *Path of a pull:* loading from and saving to the device, the rule for partial writes, the format marker and its limit: stored data the new version cannot read counts as not stored and is loaded again with the next connection. State that a new list in the feed needs an object store and a higher database version.
  - *Sign-in:* fallback to the stored user, clearing on sign-out.
  - *Client data layer*, first paragraph: the unit test also keeps components from injecting `LocalStore`, except `SignOutForm`; `MainLayout` uses `SyncService` to load the collection after the sign-in, first from the device, then from the server.
  - *Client data layer*, second paragraph: `HasLoadFailed` tells pages that the collection could be loaded neither from the device nor from the server. With stored data, a failed pull leaves it `false`.
- `docs/operations.md`, *Restore:* one sentence: the devices notice the restored database at their next synchronization and load the collection again.

## Tests
Client, `tests/Tsundoku.Client.Tests` (bUnit `JSInterop` with a set-up module; loose mode returns no stored data, so existing tests keep their behavior):

| Class | Asserts |
|---|---|
| `Features/Sync/LocalStoreTests` (new) | Changes are passed with `since` and format; another format returns the data with cursor 0; the same format keeps the cursor; a failing import or function gives no data and no exception; `UnreadableDataCountsAsNotStored`: a stored collection with a series that lacks a required property, and a stored user that lacks one, give `null` without an exception; `NothingIsSavedAfterClear`; `ClearWaitsForRunningSave`: with a save that has not ended, `clear` is only called after it, also if it fails, and a save waiting behind it is dropped; every list property of `SyncChangesResponse` has an object store in `local-store.js` (text check like `ScanFeedbackTests`) |
| `Features/Sync/SyncServiceTests` (new) | The stored collection is visible before the first request is answered and is loaded once; the first request carries the stored cursor and database; a failed pull keeps the stored collection with `HasLoadFailed` false; changes are saved with the `since` of their request; a failed pull saves nothing; with unreadable stored data the first request has cursor 0 and no database, and its complete answer is applied and saved |
| `Features/Sync/CollectionStoreTests` | A complete response removes entities it does not contain and accepts a lower cursor; pending commands stay visible; a partial response still merges |
| `Features/Account/AccountServiceTests` | The user is saved after loading; the stored user is returned on a network error, `500`, timeout and unreadable body; `401` and setup mode ignore it; without a stored user the result stays `Unavailable` |
| `Features/Account/SignOutFormTests` (new) | Clears, forgets the culture, then submits, in this order; submits even if clearing fails; one submission for two taps; while offline the button is disabled with the text `Common.OnlineOnly`, and a submit clears and posts nothing; it is enabled again when the connection returns |
| `Layout/MainLayoutTests`, `Features/Settings/SettingsPageTests` | Existing form assertions stay; with an unreachable server and stored data the collection is in the store |
| `Features/DataAccessConventionTests` | `LocalStore` is forbidden for components; the exceptions are `MainLayout` with `SyncService` and `SignOutForm` with `LocalStore` |
| `Infrastructure/Localization/CultureServiceTests` | `ForgetAsync` removes the key and ignores a `JSException` |

The tests with unreadable data need real deserialization, which bUnit's `JSInterop` skips because it returns the configured objects as they are. They use a small test class derived from `Microsoft.JSInterop.JSRuntime` (for example `Infrastructure/JsonJSRuntime`) that answers every call with JSON text through `DotNetDispatcher.EndInvokeJS`. Tried on the SDK of the repository: a module import and a complete `CurrentUserResponse` are read, and one without `culture` throws a `JSException` with an inner `JsonException`.

Server, `tests/Tsundoku.Server.Tests` (all need Docker, so they run in CI only):

| Class | Asserts |
|---|---|
| `Features/Sync/ChangeFeedServiceTests` | The identity is the same for two contexts and differs for another database of the same container; a cursor of another database returns everything with `IsComplete`, **also when its sequence is already above the cursor**; a cursor above the sequence of the same database does too; a current cursor returns only changes, `IsComplete` false |
| `Features/Sync/ChangeFeedServiceTests.FeedReadsOneSnapshot` (existing) | Same assertions; the collection is now committed after the query of the series instead of after the first query, and both calls pass the database, `null` and then `first.DatabaseId` |
| `Features/Sync/ChangeFeedApiTests` | `since` and `database` of the last response return only changes; an unknown `database` returns everything; without `database` the behavior is as before |

**`FeedReadsOneSnapshot` must stay able to fail.** With the position as the first query, the commit of `AfterFirstQueryInterceptor` would happen before all entity queries, and the test would pass without the snapshot. The interceptor is only used there. It becomes `AfterQueryInterceptor` with the table name as a parameter and runs its action once, after the first query that contains `FROM series `. Tried in a scratch copy on a local PostgreSQL 16 with the sequence position (without the identity) as the first query:

| Commit after | `RepeatableRead` | `ReadCommitted` |
|---|---|---|
| the first query (interceptor unchanged) | passes | **passes** |
| the query of the series (planned) | passes | fails, as it must |

`SyncTestClient` and two places in `ReadingProgressApiTests` construct `SyncService` and need a `LocalStore` whose `IJSRuntime` throws `JSException`. `SyncTestData.CreateChanges` sets the new properties (`IsComplete` false by default, so the meaning of existing tests stays).

**Chromium check** (implementer, repeated by the reviewer; script in the scratchpad, not committed). Use `dotnet publish` output of the client, because only the published service worker starts the app offline. Serve it from a small Node server with fallback to `index.html`, the Content Security Policy of `SecurityHeadersMiddleware`, and stubs for `/api/account/me`, `/api/sync/changes` and `/account/logout`.

1. Load online; the series list shows the stubbed collection. Reload once, so the service worker controls the page.
2. Delay `/api/sync/changes` and reload: the collection appears before the answer, and the request carries cursor and database.
3. Set the context offline **and stop the server**, reload: dashboard, series list and detail, orders and a volume are complete, without an error.
4. Answer with another `databaseId`, a lower cursor, `isComplete` and one series less: the series disappears, also after another offline reload.
5. Sign out: all object stores are empty, `tsundoku.culture` is gone, and the `POST` reached the server.
6. Two tabs: after pulls in alternating order, the stored entities match the stored cursor. Then import `/js/local-store.js` in the page and call `saveChanges` directly with a partial response: with `since` above the stored cursor, with another `databaseId` and with another format, neither entities nor metadata change; with a matching `since` both do.
7. App bar and settings page at 390 and 1280 px, in German and English, online and offline. Offline, the sign-out is disabled in both places **and looks disabled**: for both buttons the computed opacity is below 1 and the cursor is `default`, and hovering the icon button does not change its background. Online, the icon button looks as before. The stored collection is still there afterwards.
8. Remove a required property from a stored series and reload: offline, the pages report that the collection could not be loaded, without an unhandled error; online, the collection is complete again, also after another offline reload.

## Out of scope
- Commands sent offline still fail and are undone: #39. Further triggers of a pull: #40.
- Cover images offline and `navigator.storage.persist()`: #41. Offline, covers only appear if the HTTP cache of the browser has them. The concept counts covers to the local store, but the issue's scope names only the entities and the cursor.
- Indicator for offline and last sync, notice for an expired session: #42.

## Open questions
_None._

## Notes
- `ConnectivityService` only knows the network of the device. If the device is online but the server cannot be reached, the sign-out stays enabled: the local data is removed, and the browser then shows its error page.
- The criterion on local data is read literally, so the cached language is removed too. A user whose language differs from the browser's sees one additional reload at the next sign-in.
- Only the user's ID, display name and culture are stored, no token. On a shared device the data stays until somebody signs out, also after the session has expired.
- Pages now start from a state that can be out of date until the first pull ends. An entry added on another device can briefly be reported as not found when its page is opened directly; it appears with the pull.
- With a connection that neither works nor fails, the start still waits for `GET /api/account/me` until its timeout.
- JavaScript numbers drop trailing zeros of decimals (`7.00` becomes `7`). All displays and inputs format with a fixed pattern (`VolumeText`, `VolumeInput`, `OrderItemInput`, `CultureFormatting`), so nothing changes visibly. `databaseId` is a string because the system identifier exceeds the safe integer range.
- The repository has no test runner for JavaScript; the write rule of `saveChanges` and the emptying by `clear` are therefore only covered by steps 5 and 6 of the Chromium check. A test runner would be a new dependency; the other modules have none either.
- Another open tab does not know about the sign-out. Its partial pulls write nothing afterwards, because the stored `databaseId` is gone. Only its very first, complete pull or its request of the user could still write if it was answered before the sign-out and saved after the clearing. This window is a fraction of a second and is accepted.

## Revision
Findings of `03-plan-reviewer.md`:

| # | Addressed in |
|---|---|
| 1 (blocking) | *Approach* 6: rule `.icon-button:disabled` including no hover effect. Step 7 of the Chromium check measures the appearance in both places. |
| 2 (blocking) | *Tests* (server): `FeedReadsOneSnapshot` is named, the commit moves behind the query of the series, and the calls get the new signature. Tried with and without `RepeatableRead`. *Approach* 1 refers to it. |
| 3 (blocking) | *Approach* 3: the real guarantee replaces the wrong one, for the collection and the user; also in *Concept and documentation*. Tests `UnreadableDataCountsAsNotStored` and the complete next pull in `SyncServiceTests`; step 8 of the Chromium check. |
| 4 | *Approach* 3, *Order of writes*: `ClearAsync` waits for a running save. Test `ClearWaitsForRunningSave`. The remaining case of a second tab is under *Notes*. |
| 5 | *Approach* 2: the decision is the function `canApply`. Step 6 of the Chromium check covers skipped writes. |
| 6 | *Approach* 6 and *Tests*: `LocalStore` in `DataAccessConventionTests`, with an exception for `SignOutForm`. |
| 7 | *Concept and documentation*: both statements of `docs/architecture.md` are listed. |

Everything else is unchanged from `02-planner.md`, including the answer of the maintainer (option A, the sign-out is disabled while offline).

## Follow-up candidates
- **Covers after signing out:** `GET /api/covers/{id}` is answered with immutable cache headers, so covers and avatars stay in the HTTP cache after the sign-out. The sign-out response could send `Clear-Site-Data: "cache"`. The runtime cache planned in #41 has to be emptied on sign-out as well.
