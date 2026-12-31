Role: implementer
Commit: 95e8e8642afb05eff3fb7c4dbc39ea46745de670
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `Features/Volumes/DeleteVolumeConfirmation`, `Features/Series/DeleteEditionConfirmation`, `Features/Series/DeleteSeriesConfirmation` (`.razor`, `.razor.cs`) | New parameter `OrderItemCount`; a second paragraph with the hint if it is above 0. The questions are unchanged. | Confirmations mention order items only when there are any |
| `Features/Volumes/VolumeDetailPage.razor` | Passes the number of order items of the volume | same |
| `Features/Series/SeriesDetailPage` (`.razor`, `.razor.cs`) | `CountOrderItems` counts the items of several volumes with one query; `CountOrderItemsToDelete` does so only for the edition whose deletion is being confirmed | same |
| `Features/Series/EditionSection` (`.razor`, `.razor.cs`) | New parameter `OrderItemCount`, handed to the confirmation | same |
| `SharedResources.resx`, `SharedResources.de.resx` | New key `VolumeDetail.DeleteOrderItems` in the maintainer's wording | Texts in `en` and `de` |
| `docs/concept.md`, section 10 | Rows `/series/{id}` and `/volumes/{id}` name the hint | Documentation |

## Deviations from the plan
_None._

## Tests
The six tests of the plan were written first. Before the change the three positive ones failed because the hint paragraph was missing; the three negative ones passed, as the plan review expected.

- `VolumeDetailPageTests`: `DeletionMentionsOrderItems`, `DeletionDoesNotMentionOrderItemsOfOtherVolume`
- `SeriesDetailPageTests`: `DeletionOfEditionMentionsOrderItems`, `DeletionOfEditionDoesNotMentionOrderItemsOfOtherEdition`, `DeletionOfSeriesMentionsOrderItems`, `DeletionOfSeriesDoesNotMentionOrderItemsOfOtherSeries`

They compare the paragraphs within the confirmation component. No existing test was changed.

## Checks run
- `dotnet tool run reihitsu-format --force -- <changed .cs files>`: 0 of 7 files changed. `--check`: "0 of 431 file(s) need formatting."
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: 834 client tests and 235 server tests passed, 0 failed, 0 skipped. The integration tests did not run, because Docker is not available; CI runs them.

### Layout check in Chromium
The published Release client was served with a stubbed API and opened with Playwright. 36 of 36 combinations passed: volume, edition and series; with and without order items; `en` and `de`; 360, 390 (touch, 780 high) and 1280 px (900 high). The data has a long series title and edition name.

Checked in each combination:

- The texts are exact, with the numbers 2, 9 and 11 (including a cancelled and delivered items), and there is no hint without items.
- Every line of text and both buttons lie inside the card, and the page does not scroll horizontally.
- Both buttons are enabled after the lock, 44 px high and not covered. "Cancel" closes the confirmation. Nothing was deleted: the delete button got only a trial click, the tests cover the deletion.
- No console or page errors.

The hint takes 3 lines in `en` and 4 in `de` on a phone, 1 and 2 on the desktop, with a gap of 12 px to the question and the buttons. In German at 360 px the two buttons of the edition wrap onto two lines; they do so without the hint as well.

Not checked: other browsers, dark mode and enlarged text.

Files, outside the repository:

- Overviews: `/tmp/claude-0/s/368130715588/scratchpad/layout/sheet-phone.png` (360 px, with items), `/tmp/claude-0/s/368130715588/scratchpad/layout/sheet-desktop.png` (1280 px, with items), `/tmp/claude-0/s/368130715588/scratchpad/layout/sheet-none.png` (360 px, without items)
- Single screenshots: `/tmp/claude-0/s/368130715588/scratchpad/layout/shots/<volume|edition|series>-<items|none>-<en|de>-<360|390|1280>.png`
- Script with the stub: `/tmp/claude-0/s/368130715588/scratchpad/layout/check.js`

## Repairs
_N/A._

## Follow-up candidates
- At 360 px in German the bottom navigation cuts off "Bestellungen" and "Einstellungen" with an ellipsis (visible in `sheet-phone.png`). This is independent of the change.
