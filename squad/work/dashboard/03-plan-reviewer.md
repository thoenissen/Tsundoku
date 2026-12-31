Role: plan-reviewer
Commit: 9b5c926edf4acb5a3303949c1e0b0e1a9d3e52cd
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Approach, `DashboardPage` / `DashboardVolume` | The plan does not say which component renders the `<ul class="order-list">` and its `<li>` elements, nor their `@key`. The overdue list can contain the same volume twice, so a key of the volume ID would be a duplicate, which Blazor rejects with an exception at runtime. | `EveryOverdueItemIsListed` expects two entries for one volume, but only tests `DashboardOverview`, not the rendering. Existing lists use `<li @key="...">` (`OrderListPage.razor`, `SeriesListPage.razor`). | Key the overdue entries by the item ID and the releases by the volume ID. Render one volume with two overdue items in a page test. |
| 2 | note | Tests, `DashboardPageTests` | No test covers the cover of an entry; only the manual layout check sees it. | `ReleaseShowsValues` and `OverdueDeliveryShowsValues` list title, link, edition, shop and dates. `OrderDetailPageTests.PageShowsOrder` and `MissingValuesAreMarked` assert the cover and its absence for the order item. | Assert the `src` of the cover in one of the two tests and the missing `img` in the other. |
| 3 | note | Tests, `OverdueDeliveriesAreSorted` | The test names only the first sort key. The approach also sorts by series title and number, so dropping these keys would not fail a test. | `ReleasesAreSorted` names all three keys, `OverdueDeliveriesAreSorted` only "longest overdue first". | Add entries with the same expected date, as in `ReleasesAreSorted`. |

## Previous findings
_N/A._

## Maintainer questions
_None._

## Checked
- Coverage: compared the five acceptance criteria and the three scope items of #28 (no comments) with the plan. Each is met and has a named test or check; the sections left out are the ones the issue excludes, and the scopes of #37, #42 and #46 name them.
- Premise: read the code the plan names. `OrderItemRules.IsOpen`, `CollectionCalendar.Today`, `ValueText.FormatDate`, `OrderItemEntry.Title`, `VolumeOrderHistory.Orders`, `VolumeCommands.SetStatus`, `CollectionStore.AddPending`, the loading and failure blocks of `OrderListPage` and the CSS classes exist as described. `PlaceholderPage` is used by four other pages. `VolumeDetail.Title` stays covered by `KeysUsedInComponentsExist` through `VolumeDetailPage.razor.cs` after the title has moved. #24 and #27 are closed.
- Concept: compared the two rules with sections 7.1, 8.6, 9 and 10. Monday to Sunday agrees with the Monday reminder in 8.6 and the scope of #44, "overdue" with 8.6 and the scope of #45. An open item of a volume that is not `Ordered` is possible, because a manual status change leaves the items as they are (7.1). The additions to 7.1 and 10 are listed.
- Conventions: feature folder, reads only from the store, no commands, no inline styles, texts in both languages, no model change, no setting, no dependency.
- Tests: checked the weekdays of all dates in `ReleasesCoverWeekFromMondayToSunday` with `date`; they are right, and the Sunday case fails for a week that starts on Sunday. Sunday 23:30 UTC is Monday in Berlin and Sunday in New York. The test helpers (`SyncTestData`, `CreateChangesInTimeZone`, `ClientTestContext`, replacing `TimeProvider`) support the named tests. The rules run only in the client, so no integration test is needed. No tests were run for this review.
- Simplicity: `DashboardSection` and `DashboardVolume` each have two uses, the moved title avoids a copy, and a registry for sections is rejected with a reason. Found no smaller change that meets the scope item "extensible section structure".
- Open questions: both answers in `00-lead.md` are in the plan. The remaining choices a user sees follow from the concept or from #44 and #45; the lead has recorded that the wording of the texts goes into the pull request.

## Follow-up candidates
_None._
