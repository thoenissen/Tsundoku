Role: planner
Commit: 9dcc522cb90215b25a1f82e44133d9e9e204e708
Verdict: open questions

## Goal
The start page stops being a placeholder. It lists the ordered volumes that are released in the current week and the deliveries whose expected date has passed, so the user sees on opening the app what is about to arrive and what has to be followed up. A tap on an entry opens the page where the user can act on it. Later milestones can add their sections next to these two.

The plan is written for the recommended answers of both open questions.

## Acceptance criteria
| Criterion | Met by | Test |
|---|---|---|
| Both sections are computed from the client store | `DashboardOverview` reads only `CollectionStore`; `DashboardPage` injects only the store, `CollectionCalendar` and `NavigationManager`, and recomputes on `Store.Changed` | `DashboardOverviewTests` (rules), `DashboardPageTests.SectionsFollowPendingCommands`, existing `DataAccessConventionTests` |
| Empty sections are hidden or show a friendly empty state | A section without entries is not rendered; if no section has entries, one text says so (question 1) | `DashboardPageTests.EmptySectionIsHidden`, `DashboardPageTests.MissingEntriesAreReported` |
| Code, comments and documentation are in English | Convention | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | Commands in `AGENTS.md` | Format check, build and test run |
| All new UI texts exist in `en` and `de` | Keys below in both `.resx` files | Existing `SharedResourcesTests` (`EveryKeyExistsInAllLanguages`, `PlaceholdersMatchInAllLanguages`, `KeysUsedInComponentsExist`) |

The scope item "extensible section structure" is met by `DashboardSection` and the page layout described below.

## Approach
All paths are below `src/Tsundoku.Client`.

**`Features/Dashboard/DashboardOverview.cs`** (new, static, same role as `OrderOverview`)

- `GetReleases(CollectionStore store, DateOnly today)` returns `IReadOnlyList<VolumeDto>`: volumes with `Status == Ordered` and a `ReleaseDate` from Monday to Sunday of the week containing `today`, both included. Sorted by release date, series title, number, ID.
- `GetOverdueDeliveries(CollectionStore store, DateOnly today)` returns `IReadOnlyList<(OrderItemDto Item, OrderDto Order, VolumeDto Volume)>`, a tuple list like the one of `VolumeOrderHistory`: items that are open (`OrderItemRules.IsOpen`), have an `ExpectedDeliveryDate < today`, and whose volume is not `Received`. One entry per item. An item whose order or volume is not in the store is skipped. Sorted by expected date (longest overdue first), series title, number, item ID.
- The week starts on Monday in every culture; it must not use `CultureInfo.DateTimeFormat.FirstDayOfWeek`, which is Sunday for `en`.
- Series titles are compared with `StringComparer.CurrentCultureIgnoreCase`, as in `SeriesOverview`.
- `today` is a parameter, so the rules are testable without a clock. The page passes `CollectionCalendar.Today`, never the date of the browser.

**`Features/Dashboard/DashboardPage.razor` and `DashboardPage.razor.cs`** (replaces the placeholder)

- Same shape as `OrderListPage`: `CollectionStore`, `CollectionCalendar` and `NavigationManager` injected, lists computed in `OnInitialized` and again on `Store.Changed`, `IDisposable`, `Reload()`. It does not derive from `CollectionPage`, because it sends no commands.
- `PageTitle` and `h1` keep `Navigation.Dashboard`. While the store is not loaded, it shows the same loading and failure blocks as `OrderListPage`.
- When loaded: one `@if (list.Count > 0) { <DashboardSection ...> }` block per section, releases first, then overdue deliveries (order of the concept). If all lists are empty, only the text `Dashboard.Empty` is shown.

**`Features/Dashboard/DashboardSection.razor(.cs)`** (new)

- Parameters `Title` and `ChildContent`; renders `<section class="dashboard-section">` with an `h2` and the content. The content is free, because later sections (sync status) are not lists. A later section adds one block to the page and its condition to the "nothing to show" check. A registry or an interface for sections is not introduced: with a fixed, small number of sections it would only add indirection.

**`Features/Dashboard/DashboardVolume.razor(.cs)`** (new)

- One entry, used by both sections. Parameters `Volume`, `Href`, and `ChildContent` for the lines that differ. Injects `CollectionStore` to find edition and series, as `OrderItemEntry` does.
- Renders `<a class="order-list__item">` with a `media-summary` of `span` elements (an `a` around it, as in `SeriesListPage`): cover of the volume or the empty cover box, title "Series – Volume n", edition name, then `ChildContent`.
- Releases: `Href` is `volumes/{id}`, the line is the release date. Overdue deliveries: `Href` is `orders/{id}` (question 2), the lines are the shop and the expected date.

**`Features/Volumes/VolumeText.cs`** and **`Features/Orders/OrderItemEntry.razor.cs`**

- The title "Series – Volume n" (label instead of the number if there is one, without the series if it is missing) exists in `OrderItemEntry.Title`. Move it to `VolumeText.GetTitle(VolumeDto volume, SeriesDto? series, IStringLocalizer<SharedResources> localizer)` and use it in both places. `OrderItemEntry` keeps its placeholder for a missing volume. No visible change there.

**`wwwroot/css/app.css`**

- Reuse `.order-list`, `.order-list__item` and `.media-summary*`: a list on phones, a grid on wider screens. The only new rule is the distance between two `.dashboard-section` elements. No inline styles (Content Security Policy).

`PlaceholderPage` stays; four other pages use it. No service registration changes.

## Data and migrations
_None._

## Localization and configuration
New keys in `src/Tsundoku.Shared/Localization/SharedResources.resx` and `SharedResources.de.resx`:

| Key | en | de |
|---|---|---|
| `Dashboard.Releases` | Releases this week | Neuerscheinungen dieser Woche |
| `Dashboard.OverdueDeliveries` | Overdue deliveries | Überfällige Lieferungen |
| `Dashboard.ReleaseDate` | Release: {0} | Erscheint: {0} |
| `Dashboard.ExpectedDelivery` | Expected: {0} | Erwartet: {0} |
| `Dashboard.Empty` | Nothing needs your attention right now. | Im Moment gibt es nichts zu tun. |

Dates use `ValueText.FormatDate`. No new settings.

## Concept and documentation
`docs/concept.md`:

- Section 7.1: add two rules. A volume is *released this week* if it is `Ordered` and its release date is in the week from Monday to Sunday that contains today in the configured time zone. A delivery is *overdue* if its order item is open, the expected delivery date is before today in the configured time zone, and the volume is not `Received`.
- Section 10, row `/`: keep the list of sections and add the behavior of the two new ones: content and order of the entries, what an entry opens, hidden empty sections and the text if there are none.

`docs/architecture.md`: no change; it already requires `CollectionCalendar` for everything that depends on the current date.

## Tests
All in `tests/Tsundoku.Client.Tests`. No integration tests: the server and the database do not change.

**`Features/Dashboard/DashboardOverviewTests.cs`** (new; `CollectionStore` with `SyncTestData`)

- `ReleasesCoverWeekFromMondayToSunday` (theory): for today = Monday 2026-12-14, Thursday 2026-12-17 and Sunday 2026-12-20, releases on 12-14 and 12-20 are included, on 12-13 and 12-21 not; for today = 2026-12-31, 2027-01-03 is included and 2027-01-04 not.
- `OnlyOrderedVolumesAreReleases` (theory over every `VolumeStatus`), and a volume without a release date is left out.
- `ReleasesAreSorted`: date, then series title, then number.
- `DeliveryIsOverdueAfterExpectedDate` (theory): yesterday yes, today no, tomorrow no, no date no.
- `CancelledAndDeliveredItemsAreNotOverdue`.
- `ReceivedVolumeIsNotOverdue`: the second open item of a received volume is left out.
- `OpenItemOfVolumeWithOtherStatusIsOverdue`: volume manually set to `Wishlist`, item still open.
- `EveryOverdueItemIsListed`: one volume in two orders gives two entries, each with its own order.
- `ItemWithoutOrderOrVolumeIsSkipped`.
- `OverdueDeliveriesAreSorted`: longest overdue first.

**`Features/Dashboard/DashboardPageTests.cs`** (new; `ClientTestContext` with `FakeTimeProvider`, as in `OrderDetailPageTests`)

- `ReleaseShowsValues`: heading, link to the volume, title, edition, formatted release date; a volume with a label shows the label.
- `OverdueDeliveryShowsValues`: heading, link to the order, title, edition, shop, formatted expected date.
- `EmptySectionIsHidden` (theory, once per section): only the heading of the filled section is rendered, and not the empty text.
- `MissingEntriesAreReported`: no section, the text of `Dashboard.Empty`.
- `WeekAndOverdueFollowConfiguredTimeZone`: at Sunday 23:30 UTC, `Europe/Berlin` already shows the next week and the delivery expected on Sunday as overdue, `America/New_York` does not.
- `SectionsFollowPendingCommands`: an ordered volume that is in both sections disappears from both when `VolumeCommands.SetStatus(volume, Received)` is added with `Store.AddPending`, before the server has answered.
- `LoadingIsShownUntilCollectionIsLoaded` and `LoadFailureOffersReload`, as in `OrderListPageTests`.

**Existing tests**

- `PageTests` keeps its row for the dashboard and stays unchanged.
- `OrderDetailPageTests` (titles in the item, in the cancel question, and the placeholder) must pass unchanged after the title was moved.

**Layout check** (maintainer answer in `00-lead.md`): Chromium against a stubbed API, in phone and desktop width, in German and English, for `/` with both sections filled (several entries, a long series title, entries with and without a cover) and for `/` without entries. Nothing overflows horizontally, and the last entry is not covered by the bottom navigation. `/orders/{id}` only gets a refactoring without a change of its markup, which the tests cover.

## Out of scope
- Sections for unresolved scans, volume suggestions and sync status: excluded by the issue, and added by #37, #46 and #42, whose scope names them.
- Actions on the dashboard, such as marking a volume as received: the issue only asks for lists.
- Sharing the two rules with the server: only the reminders (#44, #45) would use them there, and moving a static method then is cheap.

## Open questions
1. **What does the dashboard show for a section without entries?** The issue allows both.
   - **A (recommended): hide it.** The page only shows what needs attention. If there is nothing at all, one text says "Nothing needs your attention right now." / "Im Moment gibt es nichts zu tun." This stays short when the page grows to five sections.
   - B: always show both headings, each with its own text such as "No releases this week." The user sees that the check exists and where entries will appear, but on most days the start page consists of empty sections.
2. **What does a tap on an overdue delivery open?** The concept does not say. A release opens its volume in either case, and an overdue delivery is one entry per volume with title, edition, shop and expected date.
   - **A (recommended): the order.** Following up happens there: link to the shop, order number, new expected date, cancellation. If the volume has arrived in the meantime, marking it as received takes one more tap, on the title of the volume.
   - B: the volume. It can be marked as received there at once; the order is one more tap away, through the order history.

## Notes
- #24 and #27 are closed, and their code is on the branch (`OrderItemRules`, `CollectionCalendar`), so nothing blocks the issue. No criterion holds already: `DashboardPage` is a placeholder.
- The week from Monday to Sunday is not a free choice: section 8.6 of the concept sends the reminder for volumes "released this week" on Mondays, and #44 calls it a digest of that week. A volume that was released earlier in the same week and is still `Ordered` therefore stays in the list.
- "Overdue" follows section 8.6 of the concept and #45, which says "open order items with `ExpectedDeliveryDate` before today and volume not received". Consequence: if a volume was ordered twice and received once, the second delivery is never shown as overdue.
- An item without an expected delivery date can never be overdue.
- A volume can appear in both sections, for example if it was released on Monday and expected on Tuesday.
- The lists are recomputed when the store changes, not at midnight. An app that stays open over midnight shows the old day until the next pull or change, like the pre-order display today. #40 adds the pull when the app becomes visible.
- `/orders/new` is still a placeholder (#26), so test data for the layout check has to come from the stubbed API.

## Revision
_N/A._

## Follow-up candidates
_None._
