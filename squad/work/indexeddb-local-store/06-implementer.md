Role: implementer
Commit: 42ef1ee
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Data/Versioning/ChangeHistoryPosition.cs`, `ChangeSequenceDatabaseFacadeExtensions.cs` | Reads the identity of the database and the last value of the change sequence in one query | Restored server |
| `src/Tsundoku.Server/Features/Sync/ChangeFeedService.cs`, `SyncEndpoints.cs` | Parameter `database`; the whole collection for a cursor of another database or above the sequence | Restored server |
| `src/Tsundoku.Shared/Features/Sync/SyncChangesResponse.cs` | `DatabaseId`, `IsComplete`; now a record | Restored server |
| `src/Tsundoku.Client/wwwroot/js/local-store.js`, `Features/Sync/LocalStore.cs`, `Features/Sync/StoredCollection.cs` | IndexedDB module, its wrapper and the shape of the loaded collection | Reload offline |
| `src/Tsundoku.Client/Features/Sync/SyncService.cs`, `SyncClient.cs`, `CollectionStore.cs`, `Program.cs` | Load from the device before the first request, save after every pull, replace the content by a complete response | Reload offline, restored server |
| `src/Tsundoku.Client/Features/Account/AccountService.cs` | Stores the user and falls back to the stored one; a timeout and an unreadable body count as `Unavailable` | Reload offline |
| `src/Tsundoku.Client/Features/Account/SignOutForm.razor(.cs)`, `Layout/MainLayout.razor`, `Features/Settings/SettingsPage.razor`, `Infrastructure/Localization/CultureService.cs` | Clears the device, then posts the form; disabled while offline | Logout removes local data |
| `src/Tsundoku.Client/wwwroot/js/app.js` | `tsundoku.submitForm`; loads the page again if the browser restores it with Back (note 8 of `05-plan-reviewer.md`) | Logout removes local data |
| `src/Tsundoku.Client/wwwroot/css/app.css` | `.icon-button:disabled` | Maintainer answer |
| `docs/concept.md`, `docs/architecture.md`, `docs/operations.md` | As listed in the plan, plus the reload after Back | Documentation |

## Deviations from the plan
- The tests were written after the production code, not first. To show that they can fail, the server tests were also run against two deliberately broken versions (see *Checks run*); the client tests were not.
- `loadCollection` returns `{ format, changes }`, which C# reads as the new class `StoredCollection`, because `SyncChangesResponse` has no format. `SyncChangesResponse` became a record, so that the cursor can be reset with `with`.
- The stored collection is loaded before the first request of any kind, also before commands, not only before a pull.
- If posting the sign-out form fails with a `JSException`, the button can be used again. An analyzer (`BL0016`) requires the call to be guarded. Test `FailedSubmissionCanBeRepeated`.
- `ChangeFeedApiTests.CoverImagesAndOtherValuesOfUsersAreNotReturned`, which the plan does not name, lists all properties of the response. The two new names were added to the expected list.
- `DataAccessConventionTests.ComponentsDoNotInjectServerAccess` is now named `ComponentsDoNotInjectDataAccess`.

## Tests
New: `LocalStoreTests`, `SyncServiceTests`, `SignOutFormTests`; test helpers `JsonJSRuntime` (client) and `NoStorageJSRuntime` (server).

Extended: `CollectionStoreTests`, `AccountServiceTests`, `MainLayoutTests`, `CultureServiceTests`, `DataAccessConventionTests`, `ChangeFeedServiceTests`, `ChangeFeedApiTests`. `SettingsPageTests` is unchanged and passes. `AfterFirstQueryInterceptor` became `AfterQueryInterceptor`.

No test covers `pageshow`, the write rule `canApply` or the CSS rule; only the Chromium check does.

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 649 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 493 passed, client 1335 passed, 0 failed
- Integration tests: Docker is not available, so they did not run in the repository. They ran in a scratch copy whose `PostgreSqlFixture` used a local PostgreSQL 16 with a role without superuser rights. The container and deployment tests were left out.
  - 320 of 322 passed. The two failures were the property list named above, since repaired, and `AniListLinkServiceTests.LinkIsRepeatedAfterDeadlock`.
  - The deadlock test passed once the role had superuser rights. The change does not touch its code.
  - Afterwards these two and all `ChangeFeed*` tests passed (17 of 17). The full integration run was not repeated.
  - With `ReadCommitted` instead of `RepeatableRead`, `FeedReadsOneSnapshot` fails. Without the comparison of the database, three cases of `CursorOfOtherDatabaseReturnsCollection` fail.
  - PostgreSQL 19 is only covered by CI. A dump and restore was not repeated; the plan records one.

### Chromium check
Script: `/tmp/claude-0/s/233473451127/scratchpad/check.js`. Output: `check.log`, screenshots in `out/`, both in the same directory. Run from there with `node check.js publish/wwwroot publish-base/wwwroot out`; the two directories are `dotnet publish -c Release src/Tsundoku.Client` of this change and of `07c5a95`. The published files were built before the commits from the same sources, so the version they show is `24740be`.

Result of the last run: 76 checks passed, 0 failed.

| Step | Result |
|---|---|
| 1 | Pass. The series list shows the stubbed collection, the service worker controls the page, IndexedDB equals the server. |
| 2 | Pass. The collection is visible while the pull is held back; the request is `?since=12&database=7000000000000000001-16385`. |
| 3 | Pass. Offline with the server stopped, dashboard, series list and detail, orders, an order and a volume are shown after a reload, without an error. |
| 4 | Pass. The series disappears, the stored cursor falls from 12 to 10, and the result is the same after an offline reload. |
| 5 | Pass for both buttons. All object stores are empty, `tsundoku.culture` is gone, one `POST` arrived. Back loads the page again, which asks for the sign-in, and the device stays empty. |
| 5, failed sign-out | Pass. With the server stopped during the sign-out, Back restores the page from the back/forward cache and it loads itself again. The collection is saved again, and a second sign-out works. |
| 6 | Pass. After five pulls in two tabs the stored entities match the stored cursor. Direct calls with `since` above the cursor, another `databaseId`, another format or an older answer change nothing; a matching one changes entities and metadata. |
| 7 | Pass at 390 and 1280 px in German and English. Online, screenshots of the app bar and the account section are identical to the base commit. Offline, both buttons are disabled with opacity 0.6 and cursor `default`, hovering does not change the icon button, and the collection stays stored, also after a forced submit. |
| 8 | Pass. Offline, the series list reports that the collection could not be loaded, without an unhandled error. Online, the request has `since=0` and the collection is complete again, also after another offline reload. Only the series list was checked. |

Playwright turns the back/forward cache off by default. The script removes the switch `--disable-back-forward-cache`; otherwise Back would not test note 8. A control confirms `persisted: true`.

## Repairs
_N/A._

## Follow-up candidates
_None._
