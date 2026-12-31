Role: reviewer
Commit: 055f6ee1e5c080013b1a3c0e963131d221f54aef
Verdict: #91: pass; #95: pass

## #91

### Scope

Full review of `origin/main...055f6ee1e5c080013b1a3c0e963131d221f54aef`. The diff is what `04-implementer.md` describes.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings

_N/A._

### Checked

- **Criteria.** The order and its items become tombstones and are returned by the change feed (`OrderCommandApiTests.DeletingOrderDeletesItems`, read from the cursor before the deletion). They disappear from the client (`OrderProjectionTests.DeletingOrderDeletesItems`, `OrderDetailPageTests.OrderIsDeletedAfterConfirmation`). The status rules of 7.1 are tested on both sides, and `ClientSynchronizationTests.ProjectionMatchesServerForDeletedOrder` compares both.
- **Answers Q1, Q2 and Q4.** Implemented as given, with the confirmed texts in `en` and `de`.
- **Rule.** Server and projection both leave out all items of the deleted order when they look for another open item, and set every volume at most once.
- **Page.** A stored deletion opens the list, also if the answer was lost; a failed request shows the order again with "Try again"; a rejected deletion is reported; the confirmation is locked against a double tap.
- **Conventions.** Command through the client data layer and the existing, authorized endpoint; soft delete through the change tracker, without `ExecuteDelete`; no model change, so no migration.
- **Concept.** 6.2, 7.1, 9 and 10 agree with the code.

### Follow-up candidates

_None._

## #95

### Scope

As for #91.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings

_N/A._

### Checked

- **Criteria.** `VolumesAreAdded` proves the items, their order, the entered values and the status `Ordered`; `AddedVolumeReopensCompletedOrder` proves the change from "Completed" to "Open"; `AddedItemHasDefaults` proves price and date.
- **Answers Q3 and Q4.** Volumes with an open item in the order are not offered; a volume whose item was cancelled is. The changed text of `CreateOrder.VolumeUnavailable` is used on both pages.
- **Page.** One command per volume in one request; the same commands are repeated after a lost answer; a refused volume has its own message; the selection is discarded on closing and on another order; nothing that `GetControls` returns changes before a valid submission.
- **`/orders/new`.** `OrderDraft` delegates to `OrderItemsDraft` with the same checks. `CreateOrderPageTests` changed only in the constant of the text.
- **Deviation.** `OtherOrderDiscardsSelection` instead of extending `OtherOrderResetsPage` is listed and covers the same behavior.
- **Concept.** The row `/orders/{id}` agrees with the code.

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 435 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: `0 Warning(s)`, `0 Error(s)`.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 856 passed, server 235 passed, 0 failed.
- `docker info` fails, so the integration tests did not run in their regular form. In an export of this head outside the repository, with `PostgreSqlFixture` pointed at a local PostgreSQL 16, `--filter "Category=Integration"` gave 196 passed and 10 failed of 206. The 10 (9 in `ContainerImageTests`, 1 in `PostgreSqlContainerTests`) all fail with `Failed to connect to Docker endpoint`. CI has to run them, and all others against `postgres:19`.
- **Effectiveness of the tests.** In the same export, 11 single changes were made one after the other, and each made at least one new test fail. Client: loading indicator while deleting, exclusion of open volumes, chosen volumes kept while the request runs, editions without a volume left out, selection as part of the controls, ascending identifiers, opening the list after a lost answer, only open items reset volumes. Server: other orders only, only open items, deletion of the items.
- No test was removed, skipped or weakened. The version of the volume expected in `DeletingDeletedEntityChangesNothing` rose because the test now also orders and resets it.

### Layout check

- **How.** Client published anew from this head; Chromium (Playwright) against the stubbed API. A copy of the implementer's script was used, extended by checks for cut text, overlapping elements and buttons lower than 40 pixels, and by a screenshot of the visible area for each full-page state. Scripts and screenshots: `/tmp/claude-0/s/234095932370/scratchpad/layout-review/` (`check.js`, `shots/`, `sheets/`).
- **Script.** `no problems` for `de` and `en` at 360, 390 and 1280 pixels, 20 states each.
- **Looked at.** All 20 states in every one of the six combinations, on contact sheets, scaled down (phone to 330 pixels per screenshot, desktop to 500 or 640):

  | | 360 and 390 (phone) | 1280 (desktop) |
  |---|---|---|
  | `de` | Good. The three actions stand below each other, as do the buttons of the delete confirmation. | Good. The actions share one row. |
  | `en` | Good. "Edit order" and "Add volumes" share a row, "Delete order" stands below; the buttons of the confirmation share a row. | Good. The actions share one row. |

- In all of them, the heading of the items keeps its distance to the actions, long shop names and titles wrap inside their cards, the message bar does not cover the last item at the end of the page, and the running deletion shows the loading indicator.
- The date fields show the American format in German as well. That is the language of this Chromium, not of the page, and `/orders/new` shows it too.

### Follow-up candidates

- The labels of the bottom navigation in German, already listed in `00-lead.md`, are confirmed: "Bestellungen" and "Einstellungen" touch at 390 pixels and are cut off at 360 pixels. This change does not touch the navigation.
