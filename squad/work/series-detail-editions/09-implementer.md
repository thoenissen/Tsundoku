Role: implementer
Commit: 3ac3b5a3148685e851be148f3d46d9e67ff5843e
Verdict: done

Merge of `origin/main` (904b137, collection overview) into the branch, as a merge commit. No code was changed beyond the three conflicts. It concerns #21 and #23 alike, so there is one section.

## Whole run

### Changes

| File | Conflict | Resolution |
|---|---|---|
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `SharedResources.de.resx` | Both sides added keys at the end of the file | All keys of both sides: first `VolumeStatus.*` and `SeriesDetail.*`, then `Collection.*` |
| `tests/Tsundoku.Client.Tests/Localization/SharedResourcesTests.cs` | The branch added `EveryVolumeStatusHasText` and `EverySeriesTypeHasText`, main added the same `EverySeriesTypeHasText` | Both tests, `EverySeriesTypeHasText` once |

Checked in the automatically merged result:

- **Resource keys:** compared by script with both parents. 138 keys per language, none twice, the same keys in both, every value from its side. The only keys missing compared to the merge base are the ten this branch renamed from `AddSeries.*` to `EditionFields.*`; nothing on main uses or changed them.
- **`CollectionStore`:** main adds `GetEditions()` and `GetVolumes()` without a parameter, without an order. The branch only orders `GetEditions(seriesId)`. No duplicate helper.
- **`app.css`:** no class is defined by both sides. Both use the existing `media-summary` rules, which neither changed.
- **`docs/concept.md`, `docs/architecture.md`:** the changes are in different rows and paragraphs and do not contradict each other. For one sentence the detail page does not follow, see *Follow-up candidates*.
- **Lock after opening the page:** the overview now links every series to the detail page, so the lock in the first second after opening (`08-implementer.md`) also applies to this way.

### Deviations from the plan

_None._

### Tests

No test was changed apart from the conflict. All tests of both sides are kept.

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --force -- <merged .cs files>` | `Formatted 0 of 14 file(s).` |
| `dotnet tool run reihitsu-format --check` | `0 of 329 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 349 passed, server 230 passed, 0 failed, 0 skipped |

- Integration tests did not run, because Docker is not available here. Neither side changes the server.
- The merged result was not opened in a browser.

### Repairs

_N/A._

### Follow-up candidates

- `SeriesDetailPage` shows the loading indicator forever if the first load of the collection fails, for example when `/series/{id}` is opened directly while the server is not reachable. Main added `CollectionStore.HasLoadFailed` for this, `SeriesListPage` uses it with the texts `Collection.LoadFailed` and `Common.TryAgain`, and `docs/architecture.md` now says that pages use it to avoid this. The detail page checks only `IsLoaded`. Not changed here, because it is new behavior and not part of the merge.
