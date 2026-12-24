Role: plan-reviewer
Commit: 723bda00cb0b263cd2040622b10f67958dda0f75
Verdict: approve

## #81

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|

_None._

### Previous findings

_N/A._ This is the first plan review of the run.

### Maintainer questions

_None._

### Checked

Everything was established by reading; no build and no tests were run.

- **Coverage:** compared the issue (no comments) with the table of acceptance criteria. Every scope item and criterion has a named test, or an existing check for language, formatting and resources. The out-of-scope items are not in the issue.
- **Premise:**
  - `CollectionStore` has `GetOrderItems(Guid)` but no overload for all items; the pairs for editions and volumes exist as described.
  - `OrderItemRules.IsOpen(bool, DateTimeOffset?)` and `OrderItemDto.IsCancelled`/`DeliveredAt`/`VolumeId` exist.
  - `SeriesListPage` rebuilds its entries on `Store.Changed`; `SeriesFilter` is scoped in `Program.cs` and in `ClientTestContext`.
  - `SeriesLanguageVolumes` is constructed only in the three files the plan names.
  - `DataAccessConventionTests` and `SharedResourcesTests.EveryKeyExistsInAllLanguages` exist.
  - #20 and #24 are closed as completed.
- **Filter logic:** compared the sketch of `MatchesVolumes` with the current method for each combination of language and missing volumes. The results are the same, also for a series without editions. Checking the two criteria independently is right without a selected language; `SeriesOverview` creates one entry per language, so with a selected language both apply to the same entry.
- **Concept:** sections 7.1 and 10. The filter is already listed in section 10, and the sentence to replace exists verbatim. Counting items instead of `VolumeStatus.Ordered` agrees with 7.1, where manual status changes leave order items as they are. The language rule is listed as a concept change and was answered by the maintainer.
- **Conventions:** the change stays in the feature folders, reads only the client store, adds no command, no model change and no setting, and has both resource texts. They match the maintainer's answer in `00-lead.md`.
- **Tests:**
  - The new tests need the new members or the new checkbox, so they fail without the change. `MissingVolumesAndOpenOrdersAreCheckedSeparately` also fails for the combined predicate the plan warns about.
  - The extra `Ordered` volumes in `LoadCollection` keep the existing expectations, because its tests only check titles and `Ordered` is not missing. Alpha and Beta together are the result of no other filter in `SearchAndFiltersSendNoRequests`.
  - `OpenOrdersFilterFollowsPendingCommands` works with the existing projection: `CommandProjection.SetStatus` delivers the open item on receipt.
  - `SyncTestData` already creates orders, items and changes containing them. No behavior depends on the database, so no integration test is needed.
- **Simplicity:** the plan extends the path of the missing volumes filter and reuses the shared rule. The store overload avoids one scan of all items per order. No smaller change without duplicating logic was found.
- **Open questions:** both earlier questions were the maintainer's and are answered. No further decision about visible behavior is taken silently.

### Follow-up candidates

_None._
