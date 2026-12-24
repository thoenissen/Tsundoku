Role: plan-reviewer
Commit: 60a94a869965fe49c707a3ad82951f665fa064cf
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 6 | note | Tests, Server | No named server test covers an unknown entity for `UpdateOrder`, `UpdateOrderItem`, `CancelOrderItem` and `MarkVolumeReceived`, a deleted volume for `MarkVolumeReceived`, or the ID of a tombstoned item for the creating commands. A missing null check or a lookup that hides tombstones would end as a server error for the whole request instead of a rejection. The client side is covered by `CommandsForUnavailableEntitiesHaveNoEffect`. No rule of 7.1 depends on this. | `SyncCommandApiTests` has a list for each case that names the existing commands: `ChangeOfUnknownEntityIsRejected`, `ChangeOfDeletedEntityIsRejectedAndLogged`, `CreateWithExistingIdIsRejected` (which includes a deleted series). The plan extends only `EveryCommandTypeIsHandled` there. `ExistingId*` says "existing" without tombstones, although the approach says "including tombstones". | Extend these lists by the new commands, and let `ExistingId*` also use the ID of an item deleted with its volume. |
| 7 | note | Concept, 7.1 | The planned text does not say what a repeated receipt does while a second item is open. Together with the existing sentence "Marking a volume as received ... sets `DeliveredAt` on its open order item" it can be read as delivering the next item, which the plan and `ReceivingAgainChangesNothing` exclude. The behavior itself is decided by Q5 = A ("The other stays open until the user cancels it"). | Plan lines 76, 122 and 150; `docs/concept.md` 7.1; Q5 in `01-planner.md`. | Add to the rule that marking a received volume as received again does not deliver a further item. |
| 8 | note | Tests, `UndoingReceiptReopensItem` (client) | The test needs different points in time for its two receipts. With one shared time both items have the `DeliveredAt` that equals `ReceivedAt`, so "reopens item 2 only" and "with the new `ReceivedAt`" cannot be checked. The plan states the rule for item IDs, but not for this. | `CommandProjectionTests`, the obvious template, passes one constant `_dispatchedAt` to every command. | Let the helper of `OrderProjectionTests` take the dispatch time, and use a new one for every receipt. |

## Previous findings
- #1: closed. Both cancellation questions were answered (`00-lead.md`), and the answers are in the approach, concept 7.1 and the tests `CancellingKeepsManualStatus` and `DeliveredItemCannotBeCancelled`.
- #2: closed. The first open item, reopening with a new receipt, the repeated receipt and the other status changes are named for `OrderCommandApiTests`; `ProjectionMatchesServerForOrders` includes the correction.
- #3: closed. `AddingUnavailableVolume*` (unknown, deleted, received), `AddingToUnknownOrder*` and `ExistingId*` exist on both sides.
- #4: closed. Explicit times for item IDs and adding out of ID order are a rule for both sides.
- #5: closed. `OrderLimits` has no price constants; `VolumeLimits` and one check serve both prices.

## Maintainer questions
_None._

## Checked
- Coverage: compared scope and acceptance criteria of #24 (no comments) with the plan's table; every rule of 7.1 has a named test. The pre-order derivation is left to #27, which is open, depends on #24 and has the logic and its unit tests in scope.
- Dependencies: #15 and #18 are closed. #25, #26, #27, #28 and #81 cover what the plan declares out of scope.
- Maintainer answers: Q1 to Q5 and both cancellation answers are folded in as recorded in `00-lead.md`. No further question of the maintainer is decided silently; see finding 7 for the repeated receipt.
- Premise: read the volume, edition and series handlers, `SyncCommandExecutor`, `SyncCommandOutcome`, `ChangeFeedService`, `VersioningInterceptor`, `CommandProjection`, `CollectionState`, `CollectionStore`, `CommandDispatcher`, `SyncCommandValidator`, `VolumeLimits` and `VolumeConfiguration`. They are as the plan describes. The price constants are used only where the plan says, so renaming the private `IsListPriceValid` of the validator does not affect the property of the same name in `VolumeInput`.
- Errors: the client compares only `DuplicateIsbn`, `DuplicateAniListMediaId` and `CoverNotFound` by name, so the two new errors need no page change.
- Versions: the interceptor raises a version once per save and only for modified entities, `Change` does the same on the client. Went through `ProjectionMatchesServerForOrders` step by step: both sides reach the same versions, and no command is a conflict with the projected `BaseVersion`.
- `ProjectionMatchesServerForOrders`: `CommandDispatcher` calls `AddPending`, which raises `Changed`, before it sends, so the copy at the first event shows the projection.
- Reopening: both columns get one instant in one save and have the same type, so they lose the same precision. This is reasoned, not executed; the server test proves it in CI.
- `EveryCommandTypeIsHandled`: the six commands fit with one command per type and without a conflict.
- Construction sites: `SyncChangesResponse` is created only in `ChangeFeedService` and `SyncTestData`, the handlers by hand only in `SyncCommandExecutorTests`; the plan names all of them.
- Concept: compared 6.1, 6.2, 7.1, 9 and 10 with the planned changes; see finding 7.
- Conventions: entities derive from `EntityBase`, foreign keys follow the enforced `ClientNoAction`, items are tombstoned explicitly, triggers are added by hand as in `AddCollectionEntities`, no new environment variable, no UI text.
- Simplicity: `OrderItemUpdater` serves three handlers, `OrderItemRules` both sides, and one command creates an order with its items because every command is a transaction of its own.
- Docker is not available (`docker info` fails); no integration test was run.
- The prompt carried no intended solution or hoped-for verdict.

## Follow-up candidates
_None_ beyond those in `04-planner.md`.
