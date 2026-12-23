Role: planner
Commit: 2642ec9cbb6fc0d8f9e7bb8ae614a0db73011bc4
Verdict: plan ready

This handover holds the whole plan and replaces `01-planner.md`. The maintainer's answers are recorded in `00-lead.md`.

## Goal

`/series` is a placeholder with an "Add series" button today. Afterwards it lists the whole shared collection: cover, title, and per edition language how many volumes were received out of how many are recorded. Users find a series by any of its titles (romanized, English, native) and narrow the list by type, language and missing volumes. Search and filters are kept while the app stays open. Searching and filtering happen in the client on the data already loaded. The page works as a list on a phone and as a grid on a desktop.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Search and filters work without server requests | `SeriesListPage` reads only `CollectionStore`; `SeriesFilter` works on entries in memory | `SeriesListPageTests.SearchAndFiltersSendNoRequests`, existing `DataAccessConventionTests.ComponentsDoNotInjectServerAccess` |
| Works on phone and desktop layouts | CSS grid `series-list` and `series-filter`: one column below 48rem, several from 48rem on | Not provable in bUnit. The implementer checks it in the installed Chromium at 360 px and 1280 px (see Tests) and records the result |
| English code, comments, documentation | All changes | Review |
| Formatter, warning-free build, tests | All changes | `reihitsu-format --check`, build, tests below |
| UI texts in `en` and `de` | Keys under Localization | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages`, `PlaceholdersMatchInAllLanguages`, `KeysUsedInComponentsExist`; new `EverySeriesTypeHasText` |

Scope items without a criterion of their own:

| Scope item | Met by | Test |
|---|---|---|
| Cover, title, languages, counts | `SeriesOverview`, `SeriesListPage` | `SeriesOverviewTests`, `SeriesListPageTests.SeriesShowsCoverTitleAndVolumes` |
| Search across all title variants | `SeriesFilter` | `SeriesFilterTests` |
| Filters type, language, missing volumes | `SeriesFilter` | `SeriesFilterTests`, `SeriesListPageTests` |
| Filter open orders | Deferred by the issue ("once orders exist"), see Out of scope | - |

## Approach

### `src/Tsundoku.Client/Features/Sync`

- `CollectionStore`: add `GetEditions()` and `GetVolumes()` without a parameter, returning all entities that are not deleted, in no particular order. Reason: `GetEditions(seriesId)` and `GetVolumes(editionId)` each scan the whole dictionary, so calling them per series and edition would be quadratic.
- `CollectionStore`: add `bool HasLoadFailed { get; private set; }` and `void ReportLoadFailure()`. The method does nothing if `IsLoaded`; otherwise it sets the property and raises `Changed`. `ApplyChanges` resets the property.
- `SyncService.PullAsync`: call `ReportLoadFailure()` after `Discard(abandoned)` when `GetChangesAsync` returned `null`. Reason: `MainLayout` pulls once and ignores the result, so this first page that shows the collection would display "Loading…" forever after a failed pull. Pages must not inject `SyncService`, so the store has to carry the state.

### `src/Tsundoku.Client/Features/Series`

- `SeriesLanguageVolumes` (sealed record): `EditionLanguage Language`, `int Received`, `int Missing`, `int Total`. All editions of one language are added up, including special editions.
- `SeriesOverviewEntry` (sealed record): `SeriesDto Series`, `IReadOnlyList<SeriesLanguageVolumes> Languages`.
- `SeriesOverview` (static class): `IReadOnlyList<SeriesOverviewEntry> Create(CollectionStore store)`. It reads each entity list once and groups with `ToLookup` (editions by series, volumes by edition).
  - Languages are in the order of the enum; a language whose edition has no volumes is listed with 0 of 0.
  - Series are sorted by `TitleRomaji` with `StringComparer.CurrentCultureIgnoreCase`, then by `Id`.
  - `Total` counts the recorded volumes, not `AniListVolumeCount`, which describes the original release and not the edition.
  - `Missing` counts `NotOwned` and `Wishlist`: a volume is missing if it is neither received nor ordered (maintainer answer 1).
- `SeriesFilter` (sealed class): settable `string? Text`, `SeriesType? Type`, `EditionLanguage? Language`, `bool HasMissingVolumes`; method `bool Matches(SeriesOverviewEntry entry)`. All criteria are combined with "and".
  - Text: split at whitespace; every word must occur in at least one of the three titles. This finds "Frieren: Beyond Journey's End" with "frieren beyond". Blank text matches everything.
  - Comparison: `CultureInfo.InvariantCulture.CompareInfo.IndexOf` with `IgnoreCase | IgnoreNonSpace | IgnoreWidth | IgnoreKanaType`. A throwaway program on the .NET 11 SDK in this sandbox confirmed that `shojo` finds `Shōjo`, `POKEMON` finds `Pokémon`, `ふりーれん` finds `フリーレン`. Not checked in the WebAssembly runtime; the client loads the full ICU data (`BlazorWebAssemblyLoadAllGlobalizationData`).
  - Language and missing volumes together: an entry matches if the selected language has missing volumes; without a language, if any language has (maintainer answer 2).
- `SeriesFilter` is registered as scoped in `Program.cs` and in `ClientTestContext`, so search and filters are kept until the app is reloaded or closed (maintainer answer 4). Nothing is written to the address or the browser storage. The page binds to it directly.
- `SeriesListPage.razor` with a new code-behind `SeriesListPage.razor.cs` (`IDisposable`), without `PlaceholderPage`:
  - Injects `CollectionStore`, `SeriesFilter`, `NavigationManager`. Keeps the entries in a field, rebuilt in `OnInitialized` and on `Store.Changed` through `InvokeAsync`, not on every key press. `Dispose` unsubscribes.
  - Keeps `<PageTitle>` from `Common.PageTitle` and `Navigation.Collection`, one `<h1>`, and the link `series/new` with the text "Add series" in every state; `PageTests` and `AddSeriesPageIsLinked` assert these.
  - States, in this order:
    1. Not loaded and `HasLoadFailed`: `Collection.LoadFailed` with `role="alert"` and a button `Common.TryAgain` that calls `Navigation.Refresh(true)`.
    2. Not loaded: `LoadingIndicator`.
    3. No series: `Collection.Empty`.
    4. Otherwise the filter controls, followed by the list or `Collection.NoMatches` with `role="status"`.
  - Controls in `<div class="series-filter" role="search">`, reusing `form__field` and `form__checkbox`: search input (`type="search"`, `@bind:event="oninput"`), two selects whose first option has an empty value for "all", one checkbox. IDs: `collection-search`, `collection-type`, `collection-language`, `collection-missing`. No `<form>`, because nothing is submitted.
  - List: `<ul class="series-list">`; each `<li @key="entry.Series.Id">` holds one link `series/{id}` around the cover (`/api/covers/{id}`, `alt=""`, `width="64" height="96" loading="lazy"`), the title, and one line per language. The existing `media-summary*` classes are reused, including the empty cover box for a series without a cover.
  - The title is `TitleRomaji`, the title under which the add flow stores and shows a series.

### `src/Tsundoku.Client/wwwroot/css/app.css`

One view that adapts, without a switch (maintainer answer 3): a list on phones, a grid of cards on wider screens.

- `.series-filter` and `.series-list`: one column by default; from `48rem` on the filter controls share a row, and the list uses `repeat(auto-fill, minmax(16rem, 1fr))`.
- `.series-list__item`: the card look of `.search-results__item` for a link, without underline, in the text color. Share the declarations by grouping the selectors.
- No inline `style` and no `Virtualize`: the Content Security Policy blocks inline styles (`docs/architecture.md`). Lazy loading of the covers limits the cost of a long list.

## Data and migrations

_None._ `SeriesDto`, `EditionDto` and `VolumeDto` already contain everything.

## Localization and configuration

New keys in `SharedResources.resx` and `SharedResources.de.resx`; no settings.

| Key | en | de |
|---|---|---|
| `SeriesType.Manga` | Manga | Manga |
| `SeriesType.LightNovel` | Light novel | Light Novel |
| `Collection.Search` | Search titles | Titel durchsuchen |
| `Collection.Type` | Type | Typ |
| `Collection.AllTypes` | All types | Alle Typen |
| `Collection.Language` | Language | Sprache |
| `Collection.AllLanguages` | All languages | Alle Sprachen |
| `Collection.MissingOnly` | Only with missing volumes | Nur mit fehlenden Bänden |
| `Collection.LanguageVolumes` | {0}: {1} of {2} received | {0}: {1} von {2} erhalten |
| `Collection.Empty` | The collection does not contain any series yet. | Die Sammlung enthält noch keine Serien. |
| `Collection.NoMatches` | No series matches the search and the filters. | Keine Serie entspricht der Suche und den Filtern. |
| `Collection.LoadFailed` | The collection could not be loaded because the server cannot be reached or reported an error. | Die Sammlung konnte nicht geladen werden, weil der Server nicht erreichbar ist oder einen Fehler gemeldet hat. |

Existing keys reused: `Navigation.Collection`, `Pages.AddSeries`, `Common.PageTitle`, `Common.TryAgain`, `EditionLanguage.*`.

## Concept and documentation

- `docs/concept.md` 7.1: add that a volume is **missing** if it is neither received nor ordered (`NotOwned` or `Wishlist`), and that a series has missing volumes if at least one of its recorded volumes is missing.
- `docs/concept.md` 10, row `/series`: search covers all titles; received and total volumes per language; the missing filter only regards the selected language; search and filters are kept until the app is reloaded or closed; a list on phones, a grid on wider screens. "has open orders" stays as the target state.
- `docs/architecture.md`, Client data layer: pages that aggregate the collection read all editions and volumes once (`SeriesOverview` as example); `HasLoadFailed` tells pages that the first pull failed.

## Tests

All in `tests/Tsundoku.Client.Tests`; no integration tests, because server and database do not change. Entities come from `SyncTestData` with `with` expressions; the store is filled with `ApplyChanges`.

`Features/Sync/CollectionStoreTests`
- `ChangesAddAndReplaceEntities` and `DeletedEntitiesAreHidden`: additionally assert the parameterless `GetEditions()` and `GetVolumes()`.
- `LoadFailureIsReportedUntilChangesArrive`: a failure sets `HasLoadFailed` and raises `Changed`; changes reset it; a failure after that is ignored.

`Layout/MainLayoutTests`
- `FailedLoadKeepsLayout`: additionally asserts `HasLoadFailed`.

`Features/Series/SeriesOverviewTests` (new)
- `VolumesAreCountedPerLanguage`: two German editions are added up, the English one is separate; one volume per status gives received 1, missing 2, total 4.
- `EditionWithoutVolumesIsListed` (0 of 0) and `SeriesWithoutEditionIsListed` (no languages).
- `DeletedEntitiesAreIgnored`: deleted series, editions and volumes do not count.
- `SeriesAreSortedByTitle`: `b`, `A`, `c` become `A`, `b`, `c`.

`Features/Series/SeriesFilterTests` (new)
- `EmptyFilterMatchesEverySeries`, also with blank text and for a series without editions.
- `TextIsFoundInEveryTitle` (theory): romanized, English and native title; case, diacritics, kana; several words, also spread over two titles; no match.
- `TypeIsCompared`, `LanguageIsCompared`.
- `MissingVolumesAreFound` (theory over `VolumeStatus`): `NotOwned` and `Wishlist` match, `Ordered` and `Received` do not; a series without volumes does not match.
- `MissingVolumesOnlyRegardSelectedLanguage`: German complete, English incomplete: matches for English and without a language, not for German.
- `CriteriaAreCombined`: a series that fails one of several criteria does not match.

`Features/Series/SeriesListPageTests`
- `AddSeriesPageIsLinked`: unchanged.
- `SeriesShowsCoverTitleAndVolumes`: link target, cover address, title and the text "German: 1 of 2 received"; a series without a cover has no `<img>`.
- `SearchAndFiltersSendNoRequests`: operates each of the four controls through its DOM event, asserts the visible titles after each step, resets each select to "all", and asserts that `Server.Requests` is empty.
- `NoMatchesAreReported`, `EmptyCollectionIsReported`.
- `LoadingIsShownUntilCollectionIsLoaded`: the indicator first, the series after `ApplyChanges` without rendering again by hand.
- `LoadFailureOffersReload`: alert shown; the button navigates with `ForceLoad`.
- `ChangedStatusUpdatesCounts`: a pending status command changes the counts of the open page.
- `FilterIsKeptWhenPageIsReopened`: set the filter, dispose the page, render it again; controls and list still reflect the filter.

`Localization/SharedResourcesTests`
- `EverySeriesTypeHasText`, like `EveryEditionLanguageHasText`, because the keys are composed.

Layout check, not committed: render the markup of the page with several series, one very long title and one series without a cover together with `app.css` in Chromium (`/opt/pw-browsers`, `/usr/bin/google-chrome`) at 360 px and 1280 px width. Expected: no horizontal scrolling, one column and several columns respectively, and controls at least 2.75rem high.

## Out of scope

- Filter "has open orders": orders do not exist (#24 is open) and the issue defers it. The status `Ordered` is no substitute, because it can be set without an order.
- Bookshelf of covers: #53.
- Automatic retry of a failed pull: #40 adds the triggers.
- Covers while offline: #41.

## Open questions

_None._

## Notes

- #18 and #19 are closed; their code is on the branch. No criterion already holds or contradicts the concept.
- Covers are loaded by the browser with `GET /api/covers/{id}` when they scroll into view, as `docs/architecture.md` prescribes. A narrowed list can therefore bring a cover into view that was not loaded yet. This is an image request, not a request of the search; bUnit does not see it.
- A link leads to `/series/{id}`, which is a placeholder until #21.
- Volumes can only become `Received` or `Ordered` in the app once #21 exists, so until then the counts show 0 received.
- Docker and the integration tests are not needed for this plan. The existing integration tests use `CollectionStore` through `SyncTestClient`; its existing members keep their signatures.
- Only recorded volumes count as missing: if AniList knows 12 volumes and 5 are recorded, the other 7 are not noticed. This was stated in the question the maintainer answered.
- The prompts of this run contained no intended solution. No memory entries were used.

## Revision

The maintainer chose option A, the recommendation, for all four open questions of `01-planner.md`, so the design did not change.

| Answer | Addressed in |
|---|---|
| 1. Missing: neither received nor ordered | `SeriesOverview` (`Missing`), `MissingVolumesAreFound`, concept 7.1 |
| 2. Counts per language; the missing filter regards only the selected language | `SeriesLanguageVolumes`, `SeriesFilter`, `VolumesAreCountedPerLanguage`, `MissingVolumesOnlyRegardSelectedLanguage`, concept 10 |
| 3. One adaptive view without a switch | `app.css`, layout check, concept 10 |
| 4. Search and filters kept until reload or closing | Scoped `SeriesFilter`, `FilterIsKeptWhenPageIsReopened`, concept 10 |

Also corrected: the example title of the text search.

## Follow-up candidates

- **Filter "has open orders" on `/series`.** Concept section 10 lists it and #20 defers it, but none of the order issues checked (#24, #25, #26, #27) contains it. It needs the order items in the client store (#24) and one more criterion in `SeriesFilter`. Create an issue or extend #25.
