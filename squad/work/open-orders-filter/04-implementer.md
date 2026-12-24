Role: implementer
Commit: d84183f2201d4e2c7536f3acfbcbb7d42e376252
Verdict: done

## #81

### Changes

Client paths are below `src/Tsundoku.Client/Features/`.

| File | What changed | Criterion |
|---|---|---|
| `Sync/CollectionStore.cs` | `GetOrderItems()` returns the items of all orders that are not deleted | Data from the client store only |
| `Series/SeriesLanguageVolumes.cs` | `WithOpenOrder`: number of volumes with an open order item | Definition of an open order |
| `Series/SeriesOverview.cs` | Counts the volumes whose items are open by `OrderItemRules.IsOpen`; `CountVolumes` receives the volumes as a list and the set of volume identifiers | Definition of an open order |
| `Series/SeriesFilter.cs` | `HasOpenOrders`; `MatchesVolumes` checks missing volumes and open orders independently within the selected language | Combinable filter, kept on return |
| `Series/SeriesListPage.razor` | Checkbox `#collection-open-orders` | Filter on `/series` |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `SharedResources.de.resx` | `Collection.OpenOrdersOnly` | Texts in `en` and `de` |
| `docs/concept.md` | Sections 7.1 and 10 as planned | Documentation |

### Deviations from the plan

_None._

### Tests

In `tests/Tsundoku.Client.Tests/Features/`. They were written before the implementation; the test project then failed to compile, only because of the missing members `WithOpenOrder`, `HasOpenOrders` and `GetOrderItems()`. No test was seen failing at run time.

- `Sync/CollectionStoreTests`: `ChangesAddAndReplaceEntities` and `DeletedEntitiesAreHidden` extended.
- `Series/SeriesOverviewTests`: new `VolumesWithOpenOrderAreCounted`; `DeletedEntitiesAreIgnored`, `VolumesAreCountedPerLanguage` and `EditionWithoutVolumesIsListed` extended.
- `Series/SeriesFilterTests`: new `OpenOrdersAreFound`, `OpenOrdersDoNotDependOnVolumeStatus`, `SeriesWithoutVolumesHasNoOpenOrders`, `OpenOrdersOnlyRegardSelectedLanguage` and `MissingVolumesAndOpenOrdersAreCheckedSeparately`; `CriteriaAreCombined` extended.
- `Series/SeriesListPageTests`: new `OpenOrdersFilterFollowsPendingCommands`; `SearchAndFiltersSendNoRequests`, `FilterIsKeptWhenPageIsReopened` and the data of `LoadCollection` extended.

### Checks run

- `dotnet tool run reihitsu-format --force -- <changed .cs files>`: `Formatted 0 of 8 file(s)` on the final state.
- `dotnet tool run reihitsu-format --check`: `0 of 380 file(s) need formatting`, exit code 0.
- `dotnet build -c Release`: succeeded, 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 619 passed, `Tsundoku.Server.Tests` 235 passed, none failed or skipped.
- The integration tests did not run, because Docker is not available (`docker info` fails). CI runs them.
- The page was not opened in a browser; the checkbox is covered by the component tests only.

### Repairs

_N/A._

### Follow-up candidates

_None._
