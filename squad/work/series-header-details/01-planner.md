Role: planner
Commit: b8639254f1a8bf1b45ad582a464dbc97030c9274
Verdict: open questions

## Goal
The header of `/series/{id}` shows the volume count according to AniList and the publication status of the series, each only if it is known. Until now both values were visible only inside the edit form. When a user changes or clears one of them in the form, the header follows as soon as the form is saved.

## Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| The header shows the volume count and the publication status if they are known | Two conditional lines in `SeriesDetailPage.razor` | `HeaderShowsSeries` (extended), `HeaderLeavesOutUnknownValues` (new) |
| A change of either value in the edit form is visible in the header | The header reads `Series` from the client store. `CommandProjection.Update(SeriesDto, UpdateSeriesCommand)` already replaces both values, so no further code is needed | `ChangedDetailsAreShownInHeader` (new); `SeriesIsEdited` (extended) for clearing both values |
| The concept describes the extended header | `docs/concept.md`, section 10, row `/series/{id}` | Review |
| Code, comments and documentation are in English | All changes; German only in `SharedResources.de.resx` | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | Implementer's and reviewer's final runs | Format check, build, tests |
| All new UI texts exist in `en` and `de` | Two new keys in both resource files | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages`, `PlaceholdersMatchInAllLanguages`, `KeysUsedInComponentsExist` |

## Approach
Only the client changes, in `src/Tsundoku.Client/Features/Series/SeriesDetailPage.razor`. The wording below is the recommended option of the open question; another answer changes only the resource texts and the expected texts in the tests, or for option B the arguments of the two lines.

In `<div class="media-summary__text">`, after the line of the type and before the AniList link, add two `<span class="media-summary__detail">` lines in this order:

1. If `Series.AniListVolumeCount != null`: `L["SeriesDetail.VolumeCount", Series.AniListVolumeCount]`
2. If `Series.PublicationStatus != null`: `L["SeriesDetail.PublicationStatus", L[$"PublicationStatus.{Series.PublicationStatus}"]]`

Decisions:

- **Compare with `null`, not with 0.** 0 is a valid value: `SyncCommandValidator` and the form accept it. It counts as known and is shown.
- **Markup instead of properties in the code-behind.** The conditions are trivial, and the type is rendered the same way.
- **Reuse the `PublicationStatus.*` texts** the edit form uses, so that the header and the form name a status identically. Nesting a localized text as an argument follows `Collection.LanguageVolumes` in `SeriesListPage.razor`.
- **`GetControls` stays unchanged.** It covers state that decides which controls are shown; the new lines are plain text, like the titles, which are not part of it either.
- **No CSS change.** `.media-summary__text` is a column, so each line stands below the previous one.

## Data and migrations
_None._ `SeriesDto` already carries `AniListVolumeCount` and `PublicationStatus`, and the synchronization already maps them (`SyncDtoMapper`).

## Localization and configuration
New keys in `src/Tsundoku.Shared/Localization/SharedResources.resx` and `SharedResources.de.resx`, directly after `SeriesDetail.OpenAniList`:

| Key | `en` | `de` |
|---|---|---|
| `SeriesDetail.VolumeCount` | Volumes according to AniList: {0} | Bände laut AniList: {0} |
| `SeriesDetail.PublicationStatus` | Publication status: {0} | Veröffentlichungsstatus: {0} |

The five status texts exist in both languages. No settings.

## Concept and documentation
`docs/concept.md`, section 10, row `/series/{id}`: replace the first sentence "Header with cover, titles, type and AniList link." with "Header with cover, titles, type, volume count according to AniList, publication status and AniList link; a missing volume count or publication status is left out."

Section 6.2 already lists both values as optional and stays unchanged. `docs/architecture.md` does not describe the header.

## Tests
All in `tests/Tsundoku.Client.Tests`, class `Features/Series/SeriesDetailPageTests`. Write them first; the new and extended assertions fail until the header is changed, except the cases named below.

- **`HeaderShowsSeries` (extend):** store the series additionally with `AniListVolumeCount = 12` and `PublicationStatus = PublicationStatus.Hiatus`. The `.media-summary__detail` texts are exactly `Native`, `Light novel`, `Volumes according to AniList: 12`, `Publication status: On hiatus`. Add both values to the summary comment of the test.
- **`HeaderLeavesOutUnknownValues` (new theory, after `HeaderShowsSeries`):** parameters `int? volumeCount`, `PublicationStatus? status`, `string[] expected`. The `.media-summary__detail` texts are exactly `expected`; `_series` contributes only `Manga`.
  - `null`, `null`: `Manga` (passes already; guards against empty lines)
  - `0`, `null`: `Manga`, `Volumes according to AniList: 0`
  - `null`, `Finished`: `Manga`, `Publication status: Completed`
- **`ChangedDetailsAreShownInHeader` (new, after `SeriesIsEdited`):** store the series with 12 and `Hiatus`, open "Edit series", change `#series-form-volume-count` to `14` and `#series-form-publication-status` to `Finished`, wait with `WaitForUnlockAsync` and submit as `SeriesIsEdited` does. The `.media-summary__detail` texts are then exactly `Manga`, `Volumes according to AniList: 14`, `Publication status: Completed`.
- **`SeriesIsEdited` (extend):** the test already clears both values and expects the header to be exactly `New native`, `Manga` afterwards; keep that assertion. Add an assertion before the form is submitted that the header shows `Volumes according to AniList: 12` and `Publication status: On hiatus`, so that the later one proves that they disappear.

No integration tests: nothing on the server or in the database changes.

## Out of scope
- The collection overview, as the issue states.
- The results of the AniList search on `/series/new` (`AniListMediaSummary`); the issue names only `/series/{id}`.

## Open questions
**How are the two values worded in the header?** The issue does not say, and the texts are visible to the user. The other lines of the header (titles, type) have no label.

- **A. Both with a label (recommended):** "Volumes according to AniList: 12" and "Publication status: On hiatus"; German "Bände laut AniList: 12" and "Veröffentlichungsstatus: Pausiert". The wording matches the edit form. It is clear that the count is not the number of volumes in the collection, and that "Completed" describes the publication and not the user's own collection. The lines are longer than the others.
- **B. Label only for the count:** "Volumes according to AniList: 12" and "On hiatus"; German "Bände laut AniList: 12" and "Pausiert". Shorter and in line with the type, but "Completed" or "Cancelled" alone can be read as the state of the user's own collection. `SeriesDetail.PublicationStatus` is not needed then.
- **C. Both short:** "12 volumes" and "On hiatus"; German "12 Bände" and "Pausiert". The most compact form, but the count can be mistaken for the volumes in the collection, which the same page lists below, and the singular needs a text of its own ("1 volume").

Recommendation: A.

## Notes
- The dependency #83 is closed, and its edit form is part of the current code. No criterion already holds, and none contradicts the concept.
- The second criterion needs no production code beyond the two lines. The header stays visible while the form is open and shows the saved values until the change is sent.
- Docker is not available in this environment, so the implementer and the reviewer run the tests with `--filter "Category!=Integration"`.
- The issue was read through the REST API, because `gh issue view` does not work here. It has no comments.

## Revision
_N/A._

## Follow-up candidates
_None._
