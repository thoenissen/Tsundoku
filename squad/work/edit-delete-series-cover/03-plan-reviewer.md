Role: plan-reviewer
Commit: d2edff79d4e61a6a880a7d65de237aff987103cb
Verdict: #78: approve; #83: approve

Reviewed plan: `02-planner.md`. The notes below are for the implementer, who reads this file; none needs a plan revision.

## #78

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Client services, Concept and documentation | The plan reasons that concept 9 "lists AniList as online-only". It lists "AniList search, metadata lookup, AniList linking, push setup", not covers from AniList. The planned change only touches the sentence in *Push*, so the list would stay incomplete although the button is disabled offline | `docs/concept.md`, section 9, *Online-only features* | Also name taking a cover from AniList in that list. The sentence in 8.1 that only "the search endpoint" answers `503` / `502` needs the new endpoint as well |
| 2 | note | Page | The size limit in megabytes is a private constant of `VolumeDetailPage`. The plan needs it twice more, for the hint in `SeriesCoverForm` and for `CoverRefused` in `SeriesDetailPage`, and does not say where it comes from | `VolumeDetailPage.razor.cs`, `MaxCoverMegabytes` | Define it once, for example in `CoverLimits`, instead of three times |
| 3 | note | Tests | The forms of the series sit above the editions, so opening and closing them moves "Add volume n" under the finger. `GetControls` covers this, but no named test proves it for the new forms (both issues) | `SeriesDetailPageTests.DoubleTapOnCancelDoesNotAddVolume` is a theory over the opening buttons | Add "Edit series", "Change cover" and "Delete series" as cases of this theory. This extends the test and does not weaken it |
| 4 | note | Goal | "With one tap" is exact only inside the open form. From the page it is two taps: "Change cover", then "Use cover from AniList" | *Page*: the button opens the form in the place of the buttons | Describe it in the concept as an action of the cover form. `01-planner.md` Q1 stated that the form opens with "Change cover" in every option, so this is no new decision; the lead can mention it under the review notes of the pull request |

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- Coverage: each criterion has a named test; assigning, replacing, removing and the unknown or deleted cover are tested on the server, in the projection and on the page. Both sources the issue names (upload, AniList) are planned.
- Premise: read `SeriesCommandHandler`, `VolumeCommandHandler.SetCoverAsync`, `SyncCommand`, `SyncCommandValidator`, `CommandProjection`, `AniListClient`, `AniListEndpoints`, `AniListSearchClient`, `CoverClient`, `CollectionPage`, `VolumeDetailPage`, `SeriesDetailPage`. They are as described. `GetMediaAsync` has no caller in `src`, returns `null` for a 404, and its query and mapper already return the cover path. `Series.CoverImageId` and its foreign key exist, so no migration is needed. #19 and #21 are closed.
- Lock: `PrepareAndSubmitAsync` ignores `IsLocked`, and its remark excludes a start by tap, so the explicit check in `UseAniListCoverAsync` and the new remark are both needed.
- Concept: 6.2, 8.1, 9 and 10 read; the deviations are listed as concept changes, except finding 1.
- Conventions: writing goes through a command; storing an image through `CoverClient` / `AniListSearchClient` is the documented exception. The new endpoint inherits the authorization of the `/api` group. No setting, no variable; the new keys exist in `en` and `de`.
- Tests: `EveryCommandTypeIsHandled`, `EveryCommandTypeSurvivesRoundTrip` and the page tests fail without the change. The base version 3 for the following `DeleteSeries` is right if the cover command comes after `UpdateSeries`. `ClientTestContext` already registers every service the page newly injects.
- Simplicity: the command, its handler and the upload follow the volume pattern; the endpoint wraps an existing method.
- Open questions: the recorded maintainer answer (option A) matches the plan.

### Follow-up candidates

_None._

## #83

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 5 | note | Acceptance criteria, Tests | "No test proves it yet" is wrong for the server. An existing integration test creates a series, deletes it and then applies the creation of another one with the same AniList ID. The store lookup that ignores a deleted series is tested as well. The approach does not rest on this statement, so it does not block, but the planned `SyncCommandApiTests.DeletedSeriesCanBeAddedAgain` mostly repeats a test | `SyncCommandApiTests.DuplicateAniListMediaIdIsRejected` (last line; `ApplyAsync` asserts `Applied`), `CollectionStoreTests.SeriesIsFoundByAniListMediaId` | Name the existing test as the proof and leave the new integration test out, or keep it only for what is new: the feed with the tombstone and the new series. `AddSeriesPageTests.DeletedSeriesCanBeAddedAgain` is new and stays |

Finding 3 also concerns this issue.

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- Coverage: each criterion has a named test; the confirmation names the series and both numbers, and the overview opens after the deletion. Unanswered commands and double taps, which the issue asks for, have their own tests for editing and deleting.
- Premise: `UpdateSeriesCommand` and `DeleteSeriesCommand` exist and are handled. The update replaces all six values and leaves the cover; the deletion includes editions and volumes. The unique index on `AniListMediaId` has the filter `NOT is_deleted`. The one wrong statement is finding 5. #21 and #23 are closed.
- Deletion flow: `LeaveAfterDeletion` for `Answered` and `Unanswered`, and the `LoadingIndicator` while `IsBusy`, match `VolumeDetailPage`. The projection hides the series before the answer, so both are needed.
- Validation: the rules of `SeriesInput` equal `SyncCommandValidator.AreSeriesValuesValid` (title required, lengths, count `null` or at least 0).
- Concept: 6.2, 8.3 and 10 read. No described background job overwrites values of a series, as the plan says.
- Conventions: no server or model change; feature folder; keys in `en` and `de`; no inline style.
- Tests: `HeaderShowsSeries` and `MissingCoverHasNoImage` select inside `.media-summary` and stay valid with the new header.
- Simplicity: input, form, commands and confirmation follow the existing edition and volume classes.
- Open questions: showing the volume count and the status in the header is left to the lead as a follow-up and not decided silently.

### Follow-up candidates

_None_ beyond the one recorded in `00-lead.md`.

## Whole run

- Everything was established by reading the code at the commit above. No build and no test was run.
- The order (#83 first) is sound: #78 builds on the header card and on `SeriesCommands`.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
