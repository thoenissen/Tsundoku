Role: implementer
Commit: da9ba421400b3bafd39bebcf8556f85e1c17c7a5
Verdict: done

Last entry of `Decisions` in `00-lead.md`: `SeriesDetailPage` reports a failed first load of the collection. It concerns the page of #21, which #23 shares, so there is one section. The prompt carried no solution, cause or hoped-for verdict.

## Whole run

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Series/SeriesDetailPage.razor(.cs)` | If the first load has failed, the page shows `Collection.LoadFailed` and a `Common.TryAgain` button that reloads the application, with the same markup and call as `SeriesListPage`. The heading stays | Decision |
| `SeriesDetailPage.razor.cs`, `GetControls` | `IsLoaded` and `HasLoadFailed` are part of the state that starts the lock | Decision; rule for `GetControls` in `docs/architecture.md` |
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests.cs` | Two tests, see below | Decision |

- **Why `GetControls`:** if the server accepts a new series but the pull after it fails, and the collection was never loaded, the series is already known while the failure is shown. When a later pull succeeds, "Add volume N" replaces "Try again", and none of the previous values of `GetControls` changes. A tap at that moment added a volume.
- `HasLoadFailed` is included because of the documented rule. `IsLoaded` alone is enough for the test, because both change together when the collection arrives.
- No new texts. `docs/concept.md` and `docs/architecture.md` already describe the behavior and were not changed.

### Deviations from the plan

_None._

### Tests

| New test | Before the change |
|---|---|
| `LoadFailureOffersReload`: failed pull, text, no loading indicator, reload; a later successful pull shows the edition | Failed: no element with `role="alert"` |
| `TapOnReloadDoesNotAddVolumeWhenCollectionArrives`: the case described above | Failed: no "Try again"; with the message but the old `GetControls` it failed because a second request was sent |

No existing test was changed.

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --force -- <changed .cs files>` | `Formatted 0 of 2 file(s).` |
| `dotnet tool run reihitsu-format --check` | `0 of 329 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 351 passed, server 230 passed, 0 failed, 0 skipped |

- Integration tests did not run, because Docker is not available here. The server is unchanged.
- The page was not opened in a browser.

### Repairs

_N/A._

### Follow-up candidates

_None._
