Role: reviewer
Commit: d627c5c3989192de6214cbf2b028c04673239003
Verdict: #78: findings; #83: pass

## #78

### Scope

Full review of `d627c5c` against `origin/main`. The checkout was this SHA, and the diff is what `04-implementer.md` describes; the commits after `269bd37` only touch `squad/work/`.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking (missing test; the production code is correct) | `SeriesDetailPage.razor.cs`, `GetControls`, element `Series?.CoverImageId != null`; `SeriesDetailPageTests` | The element locks "Remove cover" when the button appears while the cover form is already open, and no test proves it. With the element removed, all 526 client tests still pass. What it prevents: the form is open for a series without a cover, a pull brings the cover another user has just assigned, and "Remove cover" appears where "Cancel" was. Without the element, a tap at that moment sends `SetSeriesCoverCommand` with `null` and the new version, so the cover is removed without a conflict. `VolumeDetailPageTests.UploadedCoverIsAssigned` proves the same rule for the page of a volume | Add a test: open the form without a cover and wait for the unlock, store the series with a cover and a higher version, pull, tap "Remove cover" at once, expect the button to be disabled and no command to be sent. A throwaway test of this shape (it asserted only that no command is sent) passed with the current code and failed with the element removed |

### Previous findings

_N/A._

### Criteria

- Add, replace, remove: holds; proved on the server, in the projection and on the page, for both sources.
- Other values keep the cover: holds; `SeriesIsEdited`, `CommandsKeepAssignedCovers`, `ChangesKeepCover`.
- Unknown or deleted cover rejected: holds; `UnknownCoverOfExistingSeriesIsRejected`, `RejectedCoverIsReported`.
- Texts in `en` and `de`, English: hold.
- The new endpoint is inside the `/api` group, which requires authorization. The three listed deviations only add or split tests and are justified.

### Follow-up candidates

_None._

## #83

### Scope

As for #78.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 2 | note | `src/Tsundoku.Client/wwwroot/css/app.css`, `.series-header`; `DeleteSeriesConfirmation.razor` | The confirmation puts the title into a plain `<p>`. `.series-title` and `.edition` break long words with `overflow-wrap: anywhere`, but `.series-header` does not, so a long title without spaces can run out of the card on a phone. Found by reading the CSS, not in a browser | Add `.series-header` to the rule of `.series-title, .edition` |

### Previous findings

_N/A._

### Criteria

- Values can be changed, cover, editions and volumes are kept: holds; `SeriesIsEdited`, `SeriesEditIsBasedOnVersionShown`, `InvalidSeriesIsNotSent`.
- Deletion after a confirmation, with editions and volumes: holds; `SeriesIsDeletedAfterConfirmation`, `DeletingSeriesDeletesEditionsAndVolumes`; lost answers and double taps have their own tests.
- A deleted series can be added again: holds; `AddSeriesPageTests.DeletedSeriesCanBeAddedAgain`, `SyncCommandApiTests.DuplicateAniListMediaIdIsRejected`. Leaving out the planned integration test is decided in `00-lead.md`.
- Texts in `en` and `de`, English: hold.

### Follow-up candidates

_None_ beyond the one recorded in `00-lead.md`.

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 356 file(s) need formatting.`
- `dotnet build -c Release`: `0 Warning(s)`, exit code 0
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client `Failed: 0, Passed: 526, Skipped: 0`; server `Failed: 0, Passed: 235, Skipped: 0`
- Docker is not available, so the integration tests did not run in their normal form. As a substitute, a copy of the repository outside the checkout ran the server tests against a local PostgreSQL 16, with only `PostgreSqlFixture` changed to connect to it and with analyzers off: 395 of 395 passed, including `SeriesCoverIsAssignedReplacedAndRemoved`, `UnknownCoverOfExistingSeriesIsRejected`, `EveryCommandTypeIsHandled`, `ChangeOfDeletedEntityIsRejectedAndLogged` and `ChangeOfUnknownEntityIsRejected`. The repository pins `postgres:19`, so CI remains the authoritative run.
- Not run at all: the tests in `Deployment` and `PostgreSqlContainerTests`, which need Docker.
- Test effectiveness, in the same copy: seven single mutations of the client code. Six were caught by the expected test: no `LeaveAfterDeletion` for a lost answer, no `LoadingIndicator` while busy, no special case for `CoverNotFound`, an upload that reads the page state afterwards, a series form based on the live version, a cover form that ignores the connectivity. The seventh is finding 1.
- Not checked: the layout in a browser, and the real AniList API.

### Other checks

- No existing test was weakened, skipped or deleted: `SeriesDetailPageTests` only has additions (`git diff --patience`), and the changed tests in `AniListEndpointsTests` and `SyncCommandSerializationTests` became theories that keep their old case.
- `docs/concept.md` (6.2, 8.1, 9, 10) and `docs/architecture.md` agree with the change. No `TODO` and no issue number in source.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
