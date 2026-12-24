Role: plan-reviewer
Commit: 08a5b02c516d0b32ed76b11e30b52dadda5ff822
Verdict: #25: approve; #27: revise

Reviewed: `02-planner.md`. Finding numbers count across both issues.

## #25

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 2 | note | Approach, Shared, `OrderUrl` | "Scheme and length check" is incomplete: the private `IsUrlValid` also rejects the NUL character through `IsOptionalTextValid`, which stays private in `SyncCommandValidator`. `Uri.TryCreate` accepts it (`https://example.com/a\0b` gives `True`, run locally), and PostgreSQL cannot store it. | `src/Tsundoku.Shared/Features/Sync/SyncCommandValidator.cs`, `IsOptionalTextValid` and `IsUrlValid`. The existing `AssertText` cases of `SyncCommandValidatorTests` for `Url` would catch the omission. | Name the NUL check as part of the moved rule and add the case to `OrderUrlTests`. |
| 3 | note | Approach, List and Concept | Two readings of the issue were not among the maintainer's questions: an order without items counts as completed, and "x of y delivered" leaves cancelled items out of y. Both are stated openly, recorded or consistent with the answer to Q2, and follow from the wording "all items", so they do not block. The count rule is missing from the concept changes. | `00-lead.md`, Q1 to Q4; *Concept and documentation* of #25 names completion and total, not the counts | Add the count rule to the text for concept 10; the lead can mention both when it next writes to the maintainer. |
| 4 | note | Approach, List, Detail, Volume page | Four places need a date or price with the placeholder "–" (list, detail page, `OrderItemEntry`, `VolumeOrderHistory`). The helpers for it are private in `VolumeDetailPage`, and the plan does not say where the shared ones live, so copies are likely. | `VolumeDetailPage.razor.cs`: `MissingValue`, `FormatDate`, `FormatPrice`, `GetTextOrPlaceholder` | Say whether they move to one shared helper. |

### Previous findings
_N/A._

### Maintainer questions
_None._

### Checked
- Coverage: both functional criteria and every scope item have a named test; the state of delivered items without a date is stated as out of scope and matches the issue text.
- Premise: read `CollectionStore`, `CollectionPage`, `CommandProjection`, `SyncCommandValidator`, `OrderCommandHandler`, `OrderItemRules`, the order DTOs and commands, `SeriesListPage`, `SeriesFilter`, `SeriesDetailPage`, `VolumeDetailPage`, `VolumeForm`, `VolumeInput`, `VolumeText`. The described types and behavior exist; `UpdateItemAsync` accepts delivered and cancelled items, `CancelItemAsync` rejects delivered ones. #24 is closed.
- Existing tests named by the plan: the `Cancelling...` tests exist in `OrderProjectionTests` and `OrderCommandApiTests`; `PageTests` expects "Orders" and "Order".
- Concept: 6.2, 7.1, 9 and 10 read; the plan extends 7.1 and 10 and contradicts nothing there. The answers to Q1 to Q3 are folded in as recorded.
- Conventions: store and commands only, feature folders, no model change, no new variable, new keys in `en` and `de` with matching placeholders, no key exists twice in the current resources.
- Tests: each named test needs new code or a new page to pass; the double tap, retry and version cases match the behavior of `CollectionPage`.
- Simplicity: no new dependency or setting; the forms and `VolumeText` reuse existing patterns.
- Scope boundaries: #26, #81, #91 and #92 are open and cover what the plan leaves out.

### Follow-up candidates
_None._ The plan already lists its own.

## #27

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Tests, *Adjust* | The list of tests to adjust misses `ChangeFeedApiTests.UsersAndCoverImagesAreNotReturned`. It asserts the exact property names of the change feed, so the new `timeZone` property makes it fail. The test is an integration test and Docker is not available here, so no role of the run would see the failure; it would first show in CI. | `tests/Tsundoku.Server.Tests/Features/Sync/ChangeFeedApiTests.cs:166`: `Assert.Equal(["cursor", "editions", "orderItems", "orders", "series", "volumes"], ...)`; `docker info` fails | Name this test and its new expected list in the plan. Keep the comparison exact: it then also proves that no other setting is returned, which is the limit of the answer to Q4. |
| 5 | note | Tests, *Adjust* | `SyncTestData.CreateChanges(long cursor, params SyncEntityDto[] entities)` cannot take an optional parameter without breaking its positional callers: `params` has to be last, and before it the parameter would receive the first entity. | `tests/Tsundoku.Client.Tests/Features/Sync/SyncTestData.cs`; calls such as `CreateChanges(1, series)` in `MainLayoutTests` | An overload or a separate method that takes the zone. |
| 6 | note | Concept and documentation | The documentation comment of `GeneralOptions.TimeZone` ("time zone used for schedules") becomes incomplete, because the zone also decides about pre-orders. | `src/Tsundoku.Server/Infrastructure/Settings/GeneralOptions.cs` | Update the comment with the change. |

### Previous findings
_N/A._

### Maintainer questions
_None._

### Checked
- Coverage: the criterion is proved by the rule, the calendar and the tile with an advanced clock; each of the three places of the badge has a test.
- Premise: `GeneralOptions.TimeZone` exists with the default `Europe/Berlin` and no API returns it; `ChangeFeedService` is constructed in one test only; `SyncChangesResponse` is created in `ChangeFeedService` and `SyncTestData` only; `IOptionsMonitor<GeneralOptions>` is already injected in `TsundokuOpenIdConnectEvents`. Searched all tests for the feed's shape, which led to finding 1.
- Time zone data: `Europe/Berlin`, `Asia/Tokyo` and `America/New_York` are found in `dotnet.native.wasm` of runtime pack 11.0.1; no project file sets `InvariantTimezone`.
- `TimeZoneIsReturned` is feasible: `SyncApiTestBase` creates a database and a server per test, and `SystemSettingsServiceTests` shows that a written zone is visible at once.
- Concept: the change of 6.2 matches the approved answer to Q4; 7.1, 9 and 10 are updated in the same pull request.
- Conventions: `DataAccessConventionTests` forbids only HTTP and sync services, so injecting `CollectionCalendar` is allowed; nothing derived is stored; no migration needed.
- Simplicity: one rule, one service and one property; no timer and no new endpoint.

### Follow-up candidates
_None._ The plan already lists its own.

## Whole run
- No build or test was run; the statements come from reading the code and one local check of `Uri.TryCreate`.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
