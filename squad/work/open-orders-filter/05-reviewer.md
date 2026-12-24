Role: reviewer
Commit: c73b305e916a113a1526bcb100c5e20a36b4e188
Verdict: pass

## #81

### Scope

Full review of `c73b305e916a113a1526bcb100c5e20a36b4e188` against `origin/main` (`eef5e5857cc4fb24275319e617b48b27e641842e`). The checkout was at this SHA with a clean tree, and the diff is what `04-implementer.md` describes.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings

_N/A._

### Checks run

- `docker info`: fails, so the integration tests did not run. CI runs them.
- `dotnet tool run reihitsu-format --check`: `0 of 380 file(s) need formatting.`
- `dotnet build -c Release`: `Build succeeded.`, 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 619 passed, `Tsundoku.Server.Tests` 235 passed, none failed or skipped.
- Effectiveness of the tests: `04-implementer.md` states that no new test was seen failing at run time. The reviewer therefore broke the change in a copy outside the repository, one mutation at a time, and ran the series and `CollectionStoreTests` tests (190 passed unmodified). Each mutation was detected:

| Mutation | Failing tests |
|---|---|
| New checkbox bound to `HasMissingVolumes` | `SearchAndFiltersSendNoRequests`, `OpenOrdersFilterFollowsPendingCommands` |
| Open orders ignore the selected language | `OpenOrdersOnlyRegardSelectedLanguage`, `MissingVolumesAndOpenOrdersAreCheckedSeparately` |
| Missing volume and open order required in the same language | `MissingVolumesAndOpenOrdersAreCheckedSeparately` |
| `VolumeStatus.Ordered` instead of the order items | `OpenOrdersAreFound`, `OpenOrdersDoNotDependOnVolumeStatus`, `VolumesAreCountedPerLanguage` |
| Cancelled items count as open | `OpenOrdersAreFound`, `VolumesWithOpenOrderAreCounted` |
| `GetOrderItems()` returns deleted items | `SeriesOverviewTests.DeletedEntitiesAreIgnored`, `CollectionStoreTests.DeletedEntitiesAreHidden` |

- By reading:
  - Without the new filter, `SeriesFilter.MatchesVolumes` gives the same results as before for each combination of language and missing volumes, also for a series without editions.
  - No command deletes an order, and deleting a volume deletes its items in the client projection, so no item of a deleted parent counts.
  - The page rebuilds its entries on `Store.Changed`; `SeriesFilter` is registered as scoped, which keeps the new state like the existing filters.
  - The resource texts and the language rule match the maintainer's answers in `00-lead.md`; sections 7.1 and 10 of the concept agree with the code.
- The page was not opened in a browser. The layout of the second checkbox was only checked by reading `.series-filter` in `app.css`.

### Follow-up candidates

_None._
