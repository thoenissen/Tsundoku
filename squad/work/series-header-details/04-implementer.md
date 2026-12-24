Role: implementer
Commit: 8fbb9da0786e0e188657ba41b28116c5563c3e7a
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Series/SeriesDetailPage.razor` | Two conditional, labeled lines after the type: volume count and publication status | Header shows known values; a change is visible in the header |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `SharedResources.de.resx` | New keys `SeriesDetail.VolumeCount` and `SeriesDetail.PublicationStatus` | Texts exist in `en` and `de` |
| `docs/concept.md` | Section 10, row `/series/{id}`: first sentence describes the extended header | Concept describes the header |
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests.cs` | Two tests extended, two added | Tests added |

## Deviations from the plan
_None._

## Tests
- Extended: `HeaderShowsSeries`, `SeriesIsEdited` (header asserted while the form is open, before it is submitted).
- New: `HeaderLeavesOutUnknownValues` (three cases), `ChangedDetailsAreShownInHeader`.
- Run before the production change: 5 of the 101 cases of `SeriesDetailPageTests` failed, namely both extended tests, `ChangedDetailsAreShownInHeader`, and the `0, null` and `null, Finished` cases. The `null, null` case passed, as the plan states.

## Checks run
- `dotnet tool run reihitsu-format --force -- <changed paths>`: `Formatted 0 of 1 file(s).`
- `dotnet tool run reihitsu-format --check`: `0 of 356 file(s) need formatting.`, exit code 0
- `dotnet build -c Release`: `Build succeeded.`, 0 warnings, 0 errors
- `dotnet test -c Release --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 547 passed, `Tsundoku.Server.Tests` 235 passed, 0 failed, 0 skipped
- Not run: the integration tests, because `docker info` fails here (no daemon).
- Not checked: the header in a browser; the rendering is covered only by the component tests.

## Repairs
_N/A._

## Follow-up candidates
_None._
