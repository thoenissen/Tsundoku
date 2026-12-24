Role: plan-reviewer
Commit: b28f103a75790643d08b7dbe6b2078dfc19ab907
Verdict: #25: approve; #27: approve

Reviewed: `04-planner.md`. Finding numbers continue from `03-plan-reviewer.md` and count across both issues.

## #25

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 7 | note | Approach, Client store; Tests, `CollectionStoreTests`; Out of scope | `main` moved during the run. #81 was closed by pull request #94, merged 2026-12-24T15:36:52Z, before the commit of the plan and after the branch point. It already adds `CollectionStore.GetOrderItems()` with the signature the plan wants to add. The plan is right about the branch, but its version of the method must not reach `main`: git can merge both without a conflict, and the result does not compile. It does not block, because `squad/lead.md` has `origin/main` merged before the final build and the approach stays the same. | `main` is `8c7f1e3`, the branch starts at `eef5e58`. In a scratch clone, with the method added behind `GetOrderItems(Guid)`, the merge of `main` had no conflict and `dotnet build src/Tsundoku.Client -c Release` failed with `CS0111`. | Merge `origin/main` before the implementer starts. The implementer then uses the existing `GetOrderItems()`, adds only `GetOrderItemsOfVolume` and tests only that one. #94 also changes concept 7.1 and the row `/series` of concept 10, next to texts this plan changes, and `CollectionStoreTests`. |

### Previous findings
- #2: closed. The NUL check is part of `OrderUrl`, and `OrderUrlTests` covers it and the length.
- #3: closed. The count rule is in the text for concept 10 and in `OrderOverviewTests`. Both readings are listed for the lead to mention to the maintainer.
- #4: closed. `Components/ValueText.cs` holds the helpers for all five places.

### Maintainer questions
_None._

### Checked
- Coverage: both functional criteria and every scope item have a named test. What is left out is stated: #26, #91 and #92 are open; #81 is done (finding 7), which corrects the statement in `03-plan-reviewer.md` that it is open.
- Premise: read `CollectionStore`, `CollectionPage`, `CommandDispatcher`, `VolumeDetailPage`, `VolumeForm`, `VolumeInput`, `VolumeText`, `SyncCommandValidator`, `OrderCommandHandler`, `OrderItemRules`, `SeriesListPage`, `SeriesOverview` and the order DTOs and commands. They match the plan. The four members moved to `ValueText` exist as private members, and `_Imports.razor` imports `Tsundoku.Client.Components`. #24 is closed.
- Tests: `CollectionServerStub` stores orders and items and applies commands through `CommandProjection`, so the cancellation tests work without changing it. `PageTests` renders without a loaded collection and expects "Orders" and "Order", which the plan keeps.
- Concept: 6.2, 7.1, 9 and 10 read. The answers to Q1 to Q3 are folded in as recorded. The definition of a series with open orders that #94 adds to 7.1 agrees with the plan's rule for completed orders.
- Conventions: store and commands only, feature folders, no model change, no new variable. The new keys do not exist yet, neither here nor in #94, and their placeholders match in `en` and `de`.
- Simplicity: no new dependency or setting; apart from finding 7 nothing exists that the plan rebuilds.

### Follow-up candidates
_None._ The plan already lists its own.

## #27

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 8 | note | Approach, *The time zone reaches the client* | Two documentation comments become incomplete with the new property, like the one of finding 6: the remarks of `ChangeFeedService` list what the feed contains, and the summary of `SyncChangesResponse` says "Entities changed since a cursor". | `src/Tsundoku.Server/Features/Sync/ChangeFeedService.cs`, `src/Tsundoku.Shared/Features/Sync/SyncChangesResponse.cs` | The implementer updates both with the change. |

### Previous findings
- #1: closed. `UsersAndCoverImagesAreNotReturned` is named with its new expected list. The list is in ordinal order and the comparison stays exact.
- #5: closed. `CreateChanges` keeps its signature; `CreateChangesInTimeZone` is separate.
- #6: closed. The comment of `GeneralOptions.TimeZone` is part of the approach.

### Maintainer questions
_None._

### Checked
- Coverage: the criterion is proved by the rule, the calendar and the tile with an advanced clock; the badge has a test in each of its three places.
- Premise: `ChangeFeedService` is constructed directly only in `ChangeFeedServiceTests`, and `SyncChangesResponse` is created only in `ChangeFeedService` and `SyncTestData`. `IOptionsMonitor<GeneralOptions>` is registered through `AddOptions`.
- Existing tests: searched for assertions the change would break. Besides the one of finding 1 there is none: `SyncCommandSerializationTests` only checks contained texts, and no page or tile test shows an ordered volume with a release date.
- Test values: 2026-12-24T23:30Z is 2026-12-25 in `Europe/Berlin` and 2026-12-24 in `America/New_York`.
- Concept: the change of 6.2 stays within the answer to Q4; 7.1, 9 and 10 are updated in the same pull request.
- Conventions: `DataAccessConventionTests` allows injecting `CollectionCalendar`; nothing derived is stored; no migration is needed.
- Simplicity: one rule, one service and one property; no timer and no new endpoint.

### Follow-up candidates
_None._ The plan already lists its own.

## Whole run
- The plan was reviewed in full, not only its changes since `02-planner.md`.
- No test was run. The only build is the one of finding 7, in a scratch clone that is deleted again. The construction of `OptionsMonitor` and the time zone data of the runtime pack were not checked again.
- Docker is not available here, so the changed integration tests first run in CI.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
