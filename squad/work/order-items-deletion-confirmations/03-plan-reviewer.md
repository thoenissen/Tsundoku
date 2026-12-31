Role: plan-reviewer
Commit: 761bc58d249a294726955d9a1b46ace831739ab3
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Tests | "The paragraphs of the confirmation" cannot be selected with a plain `p` selector within an edition: the section has a paragraph of its own (`edition__detail`) and, without volumes, a placeholder. An exact comparison over the section would include them. | `EditionSection.razor`, lines 5 and 8 | Select within the component, for example `cut.FindComponent<DeleteEditionConfirmation>().FindAll("p")`, and do the same for the other two confirmations. |
| 2 | note | Tests | `AddOtherSeries` returns only the series and stores its edition without exposing it, and it adds no volume. The two series tests need a volume of the other series to attach an item to. | `SeriesDetailPageTests.AddOtherSeries` returns `SeriesDto`; `AddVolumes` needs an `EditionDto` | Create a further edition with `CreateEdition(other, ...)`, store it and use `AddVolumes` on it. The helper need not change. |

## Previous findings
_N/A._

## Maintainer questions
_None._

## Checked
- **Coverage:** compared the issue (it has no comments) with the plan. Each of the three confirmations has a positive and a negative test; the language, format and resource criteria are covered. The layout check instructed in `00-lead.md` is planned with both widths and both languages.
- **Premise:** read the three confirmations, both pages, `EditionSection`, `CollectionStore`, `CommandProjection` and `OrderItemUpdater`. The named members exist and behave as described. `GetOrderItems()` and `GetOrderItemsOfVolume` leave out deleted items only, and the client projection and the server delete the items of a volume in every state, so the count matches what the client knows will be deleted. `OrderHistory` does leave out items without a stored order. `CollectionPage` renders again on `Store.Changed`. #24 and #26 are closed.
- **Concept:** read sections 6.2 and 10. The planned additions to the two rows of the page table are sufficient; 6.2 already describes the deletion.
- **Conventions:** the pages read only from the client store; no model, command, setting or environment variable changes; the new key is planned in both languages, and `KeysUsedInComponentsExist` recognizes a literal key with an argument.
- **Tests:** checked by reading, nothing was run. The positive tests fail today because no hint exists. The negative ones pass today by nature, and would fail if the hint were unconditional or counted items of other volumes. The numbers distinguish a correct count from one over all items. No server behavior changes, so no integration test is needed.
- **Simplicity:** one parameter and one conditional paragraph per confirmation, one shared key, one counting method. Counting in one pass and only for the open confirmation is justified by the full scan each store query makes. No existing helper counts the items of several volumes.
- **Open questions:** the text and the number are the maintainer's decision and are recorded in `00-lead.md`; the planned wording is that of option A in `01-planner.md`. No other maintainer decision is taken silently.

## Follow-up candidates
_None._
