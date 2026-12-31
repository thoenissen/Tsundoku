Role: planner
Commit: 189a6bf
Verdict: open questions

## Goal

Whoever deletes a volume, an edition or a series is told before confirming that order items are deleted as well, and that the orders stay without these items and their prices. The hint only appears when at least one of the volumes to be deleted has an order item. Without order items the three confirmations look exactly as they do today.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| All three confirmations mention the order items when there are any | An additional paragraph in `DeleteVolumeConfirmation`, `DeleteEditionConfirmation` and `DeleteSeriesConfirmation`, shown if the new parameter `OrderItemCount` is above 0 | `VolumeDetailPageTests.DeletionMentionsOrderItems`, `SeriesDetailPageTests.DeletionOfEditionMentionsOrderItems`, `SeriesDetailPageTests.DeletionOfSeriesMentionsOrderItems` |
| They do not mention them when there are none | Same condition; the three existing question texts are not changed | `VolumeDetailPageTests.DeletionDoesNotMentionOrderItemsOfOtherVolume`, `SeriesDetailPageTests.DeletionOfEditionDoesNotMentionOrderItemsOfOtherEdition`, `SeriesDetailPageTests.DeletionOfSeriesDoesNotMentionOrderItemsOfOtherSeries` |
| Code, comments and documentation are in English | Conventions of `AGENTS.md`; German only in `SharedResources.de.resx` | Review |
| `reihitsu-format` applied, build without warnings, tests added and passing | Implementer runs format, build and tests | Final check of the reviewer, CI |
| All new UI texts exist in `en` and `de` | One new key in `SharedResources.resx` and `SharedResources.de.resx` | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages`, `PlaceholdersMatchInAllLanguages`, `KeysUsedInComponentsExist` |

## Approach

All changes are in the client, plus resources and the concept.

**The three confirmation components** (`Features/Volumes/DeleteVolumeConfirmation`, `Features/Series/DeleteEditionConfirmation`, `Features/Series/DeleteSeriesConfirmation`)

- New parameter `int OrderItemCount` with an XML documentation comment ("Number of order items deleted with the volume / edition / series"), after the existing count parameters, or after `Title` for the volume.
- Between the question and `form__actions`: a second `<p>` with the new text, only if `OrderItemCount > 0`. No new CSS class; the global `p` margin separates the paragraphs.
- Decision: a separate paragraph with one shared resource key instead of variants of the three questions. The existing texts stay untouched, as the issue asks, and the hint is worded once per language.
- Decision: no new shared component for the paragraph. It is one conditional line per confirmation.
- Decision: the count is passed in as a parameter like `VolumeCount` and `EditionCount`. The confirmations stay free of the store.

**`Features/Volumes/VolumeDetailPage.razor`**

- Pass `OrderItemCount="Store.GetOrderItemsOfVolume(Id).Count"`. Do not use `OrderHistory.Count`: it leaves out items whose order is not in the store.

**`Features/Series/SeriesDetailPage`**

- New private method in the code-behind, for example `int CountOrderItems(IReadOnlyList<VolumeDto> volumes)`: puts the volume identifiers in a set and counts the entries of `Store.GetOrderItems()` whose `VolumeId` is in it. Decision: one pass over the items instead of `GetOrderItemsOfVolume` per volume, because every list query of the store reads all entities of its type (see the remark on `OrderOverview.Create`) and an edition can have hundreds of volumes.
- `DeleteSeriesConfirmation` gets `OrderItemCount="CountOrderItems(Volumes)"`. It is evaluated only while this confirmation is open.
- `EditionSection` gets a new parameter `int OrderItemCount` and hands it to `DeleteEditionConfirmation`. The page must count only for the edition whose deletion is being confirmed, and pass 0 for all others, so that a normal render does not go through all order items once per edition. For example a private method next to `GetEditor(edition)` that returns `CountOrderItems(Store.GetVolumes(edition.Id))` if `GetEditor(edition) == SeriesDetailEditor.DeleteEdition`, otherwise 0. Document on the `EditionSection` parameter that it is only set while the deletion is being confirmed.

**What counts as an order item:** every item that is not deleted, in every state (open, delivered, cancelled). That is what the deletion removes (concept 6.2; `CommandProjection.DeleteVolume` on the client, `OrderItemUpdater` on the server) and what the issue names ("has an order item").

The store's view already contains pending commands, and the pages render again on `Store.Changed`, so the hint follows an incoming change while the confirmation is open. `GetControls` is not extended in either page: the hint replaces no controls, and `VolumeCount` behaves the same way today.

## Data and migrations

_None._ The client store already holds the order items.

## Localization and configuration

One new key, next to `VolumeDetail.DeleteQuestion` in both files, used by all three confirmations. `{0}` is the number of order items. The wording is subject to the open question.

| Key | en | de |
|---|---|---|
| `VolumeDetail.DeleteOrderItems` | This also deletes order items ({0}). The orders stay, but without these items and their prices. | Dabei werden auch Bestellpositionen ({0}) gelöscht. Die Bestellungen bleiben erhalten, aber ohne diese Positionen und ihre Preise. |

- The number in parentheses follows the existing questions ("volumes ({1})") and avoids separate singular and plural texts.
- "Items" and "Positionen" are the terms of the order page (`OrderFields.Items`, `OrderDetail.CancelItem`).
- Sharing a key across the two pages is existing practice (`VolumeDetail.CoverRefused` on the series page, `SeriesDetail.NotSaved` on the volume page).

No settings.

## Concept and documentation

`docs/concept.md`, section 10, page table:

- Row `/series/{id}`: state that the confirmations for deleting the series and an edition mention the number of order items deleted with them, if there are any.
- Row `/volumes/{id}`: the same for the confirmation for deleting the volume.

One short clause each. Section 6.2 already describes the deletion and stays. `docs/architecture.md` needs no change.

## Tests

Write the tests first; the three positive ones must fail before the change. All are bUnit tests in `tests/Tsundoku.Client.Tests`; no integration tests are needed, because nothing changes on the server. Data comes from `SyncTestData.CreateOrder` and `CreateOrderItem` through `_collection.Store`, as in `VolumeDetailPageTests` around the order history. Compare the text of the paragraphs of the confirmation, so that the question and the hint are both checked exactly.

`Features/Volumes/VolumeDetailPageTests`:

- `DeletionMentionsOrderItems`: `_volume` has an open item in one order and a cancelled one in another. After "Delete volume", the unchanged question is followed by the hint with the number 2.
- `DeletionDoesNotMentionOrderItemsOfOtherVolume`: only `_other` has an item, and `_volume` has one with `IsDeleted = true`. The confirmation shows only the question.

`Features/Series/SeriesDetailPageTests`:

- `DeletionOfEditionMentionsOrderItems`: `_first` has two volumes with one item each, one of them delivered; `_second` has a volume with an item. The confirmation of `_first` shows the unchanged question and the number 2, not 3.
- `DeletionOfEditionDoesNotMentionOrderItemsOfOtherEdition`: only a volume of `_second` has an item. The confirmation of `_first` shows only the question.
- `DeletionOfSeriesMentionsOrderItems`: items on volumes of both editions, plus an item on a volume of another series (`AddOtherSeries`). The hint shows the sum of the two editions only.
- `DeletionOfSeriesDoesNotMentionOrderItemsOfOtherSeries`: only the other series has an item. The confirmation shows only the question.

The existing `VolumeIsDeletedAfterConfirmation`, `EditionIsDeletedAfterConfirmation` and `SeriesIsDeletedAfterConfirmation` stay unchanged and must keep passing.

**Layout check in Chromium** (instruction of the maintainer in `00-lead.md`): serve the published client with a stubbed API (current user, `GET /api/sync/changes` with a series, two editions, volumes, orders and items) and open the three confirmations, each with and without order items, at phone width (about 360 to 390 px) and desktop width (about 1280 px), in `en` and `de`. Check that the hint wraps inside the card, there is no horizontal scrolling, and both buttons stay visible and usable. Chromium is installed under `/opt/pw-browsers`. Scripts, stubs and screenshots stay outside the repository; the handover records widths, languages and results.

## Out of scope

- Listing the affected orders or shops in the confirmation: the issue asks for a mention only, and the order history of the volume already links to the orders.
- Changing the three existing question texts: the issue keeps them.
- Any change to what a deletion does.

## Open questions

1. **What should the hint say?** The issue asks for a mention but gives no text. It would be a paragraph of its own below the unchanged question.
   - **A (recommended): number and consequence.** "This also deletes order items (2). The orders stay, but without these items and their prices." / „Dabei werden auch Bestellpositionen (2) gelöscht. Die Bestellungen bleiben erhalten, aber ohne diese Positionen und ihre Preise.“ The user sees how much is affected, in the same style as the number of volumes, and learns both consequences the issue describes. The number includes delivered and cancelled items, because they are deleted too.
   - **B: consequence without a number.** "This also deletes the order items. The orders stay, but without these items and their prices." / „Dabei werden auch die Bestellpositionen gelöscht. Die Bestellungen bleiben erhalten, aber ohne diese Positionen und ihre Preise.“ Reads more smoothly for a single volume, but does not show the extent for an edition or series. The parameter would become a `bool`, the key would have no placeholder, and the concept would not mention a number.

## Notes

- #24 and #26 are closed and their code is on the branch, so nothing blocks the issue.
- No criterion holds already: none of the three texts mentions order items, and none of the confirmations receives data about them.
- Cancelled items are not part of an order's total (`OrderOverview.CreateEntry`). The hint stays correct for them: the item with its price disappears from the order.
- The number is what the client store knows. An item another user adds before the next pull is deleted as well without having been counted; this follows from "data from the client store only".
- Docker is not available here. This does not limit the plan, because no integration test is affected.
- The prompt carried no intended solution, cause or verdict.

## Revision

_N/A._

## Follow-up candidates

_None._
