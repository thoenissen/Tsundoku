Role: plan-reviewer
Commit: cc47be1735da2acd0bccc20145de99d29b069947
Verdict: approve

Reviewed: `04-planner.md`, in full. Nothing was built or run; every statement below comes from reading the code.

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 7 | note | Client, `AddSeriesCommands`; tests `AddSeriesCommandsTests`, `SeriesIsCreatedWithEditionAndVolumes` | The issue asks for the series "details and cover from AniList". The plan names only the title rule; neither the approach nor a test names the media ID, `Type`, `AniListVolumeCount` and `PublicationStatus`. The last two are optional on the command, so leaving them out compiles and passes every planned test as it is described. The entered number of volumes could also end up in `AniListVolumeCount`. Not blocking, because no criterion depends on it and the fix is an assertion in a test that is planned anyway. | `SeriesDataCommand.AniListVolumeCount` and `PublicationStatus` are not `required`. The plan's test asserts "the entered values, linked IDs and the cover ID". | Assert all series values in `AddSeriesCommandsTests`, with an entered number of volumes that differs from the one of AniList. |
| 8 | note | Client, `AddSeriesPage` step 3, items 3 and 4 | Two transitions are not settled. (a) After `Failed` for the cover the text describes only the message and an editable form, while `CoverCanBeRetried` presses "Try again" after no answer. (b) It is not said whether "Create without cover" still applies when a later definite rejection makes the form editable and the user presses "Create series" again. | Step 3, item 3, offers "Try again" only for `Unavailable`; the test covers no answer, `409` and `502` alike. | (a) Name the button that repeats the attempt after `Failed`. (b) Apply the choice to that one attempt, or keep it until another series is selected; say which. |
| 9 | note | Notes; Concept 8.1 | Hiding results without any title and storing the English or native title as the main title are visible to users and were decided in the plan. They are disclosed as concept changes, but the lead's decision in `00-lead.md` only covers the page after a definite rejection. | `00-lead.md`, Decisions, last row; plan, Concept 8.1. | Name both rules in the review notes of the pull request too. No question is needed: `TitleRomaji` is required, so the alternative is that such a series cannot be added at all. |

## Previous findings

- #1 `closed`: the form limits and checks the publisher and the name, and `SyncCommandValidator.Validate` runs over all commands before the cover `PUT` and the `POST`. The server applies the same validator first. `InvalidInputIsNotSent` and `InvalidCommandsAreNotSent` would fail without the checks.
- #2 `closed`: only a missing answer repeats the same instances; every definite outcome has a row in the table and a test.
- #3 `closed`: `StubHttpMessageHandler.RespondToPrefix` is specified, including the precedence of exact paths.
- #4 `closed`: both title rules are in the concept change of 8.1.
- #5 `closed`: `SeriesAddedByOtherUserIsReportedWithoutPull`.
- #6 `closed`: the row is dropped; `StoringCoverRequiresUserAndCsrfHeader` remains.

## Maintainer questions

_None._

## Checked

- Coverage: the six criteria, both points of the issue comment and the four maintainer answers each map to a part of the plan and a named test. The departure from "Selecting a result creates the series" is the maintainer's answer 1. The scope item on AniList details is finding 7.
- Outcome table, against `CommandDispatcher`, `SyncService`, `CollectionStore` and `SyncCommandExecutor`: a missing answer discards the pending commands after the pull. Rejected commands leave the store at once; acknowledged ones stay until a pull succeeds. So `FindSeries` tells the rows apart, with and without a successful pull. Only commands that were not rejected are logged, so repeating after no answer yields `Duplicate`, and a rejected `CreateSeries` means that nothing of the batch exists.
- Late first request: if the server still works on a request the client gave up, each command is checked against the log under the change sequence lock, so the repeated batch cannot apply anything twice.
- Cover ID: `CompareWithStoredAsync` answers a tombstone or other data with `Conflict` every time, so replacing the ID after `Unavailable` is necessary; a repeat with the same data gives `AlreadyStored`.
- Premise, server: the two checks in `CreateAsync`, the shape of `UploadAsync`, the `GET`-only exemption in `ApiPaths.IsCoverImageRequest`, and `AddFromUrlAsync` without a caller in `src/` are as described. The command endpoint sets no limit on the number of commands. `CoverImageUrl` is a path of the app, so appending an ID works.
- Premise, client: `CultureService.CurrentCulture`, `Common.TryAgain`, `Pages.AddSeries`, `SetupClient` as pattern and all named existing tests exist. `StubHttpMessageHandler` answers an unmatched request with `404`, and `RecordedRequest.Path` has no query, as the plan says.
- Dependencies: #16, #17 and #18 are closed; #20, #21, #22, #23, #33, #42 and #74 are open (`gh api`).
- Concept: read 6.2, 8.1, 9 and 10. The endpoint, the title rules, the cover stored outside the outbox, `Rejected` for an unknown cover, the 500 limit and the button are listed as changes. `docs/architecture.md` contains the two-step list and the example the plan replaces.
- Conventions: no model change, so no migration. Reads go through `CollectionStore`, writes through `CommandDispatcher`; `DataAccessConventionTests` does not forbid the new client. No new setting, secret or dependency. Every new key has `en` and `de` with matching placeholders.
- Tests: compared with the fixtures. The endpoint tests without a database are possible, because the download fails before the first query. Behavior that needs the database has integration tests. The browser events in `app.js` stay a manual check, which the plan states.
- Simplicity: the additions since the previous plan reuse the existing validator and store; no new abstraction.
- Docker is not available here (`docker info` fails), so the planned integration tests run in CI only.

## Follow-up candidates

_None._ The candidate of the plan (no command changes the cover of an existing series) is confirmed: `UpdateSeriesCommand` carries no cover.
