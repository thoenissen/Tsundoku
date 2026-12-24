Role: plan-reviewer
Commit: 6811d11076d70450efaf668720ae57b05d23c116
Verdict: revise

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Approach (`GetStatusAfterCancellation`, `CancelItem`), Concept 7.1 | The plan settles two cancellation rules without asking the maintainer. (a) Cancelling the last open item of a volume that was set to `NotOwned` by hand leaves it `NotOwned`. (b) A delivered item cannot be cancelled. Both narrow a domain rule and are visible to the user in #25. | Concept 7.1: "Cancelling an order item resets the volume to `Wishlist`, unless another open order item exists for it", without a condition on the volume's status or the item's delivery. Neither point is among Q1 to Q5 of `01-planner.md` or in the answers of `00-lead.md`; the plan lists them only under concept changes. The third case, a volume that stays `Received` when its second open item is cancelled, is covered by the accepted text of Q5 = A ("the volume stays `Received`"). | Ask both questions (see `Maintainer questions`), then fold in the answers. |
| 2 | blocking | Tests, `tests/Tsundoku.Server.Tests` | No server test is named for three rules that `OrderItemUpdater` and `VolumeCommandHandler` implement separately from the client: only the first open item is delivered (Q5), `Received` to `Ordered` reopens the item (Q3), and other status changes and a repeated receipt leave the items alone. The server code has no unit tests, so nothing named would fail if it got these rules wrong. Reopening also depends on two `timestamptz` columns being equal after storage, which only a database test proves. | `OrderCommandApiTests` promises "the same rules ... with the names in the table above"; that table names only ordering, receiving, `Cancelling*` and receipt without an order. The `Revision` table maps Q3 and Q5 to tests that exist only in `OrderProjectionTests`. `ClientSynchronizationTests` covers "orders, receives and cancels", not the correction. `EveryCommandTypeIsHandled` only asserts that commands are applied. | Name integration tests for the first open item, reopening followed by a new receipt, the repeated receipt, and the other status changes. Adding the correction to the client synchronization test also proves that both sides agree. |
| 3 | blocking | Tests, `OrderProjectionTests` and `OrderCommandApiTests` | The rejections of `AddOrderItem` are not named in any test. The Q4 rule ("a received volume cannot be added to an order") is only tested through `CreateOrder`. A projection or handler that lets `AddOrderItem` turn a received volume into `Ordered`, and so loses its date of receipt, would pass. | `OrderWithUnavailableVolumeHasNoEffect` is described as "stops the whole order". `CommandsForUnavailableEntitiesHaveNoEffect` excludes both creating commands. The server test lists `VolumeReceived` and `NotFound` without the command. | Name cases for `AddOrderItem` on both sides: received, unknown and deleted volume, unknown order. |
| 4 | note | Tests, `ReceivingDeliversOnlyFirstOpenItem`, `CollectionStoreTests` | "Added first" is the smallest UUID v7. `Guid.CreateVersion7()` is random within one millisecond, so tests that create two items in a row and expect an order fail at random. | Existing tests avoid this with explicit times: `CollectionStoreTests.cs:164` and `SeriesDetailPageTests.cs:2134` use `Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(...))`. | State that these tests create item IDs with explicit times, on both sides, and add the items out of ID order. |
| 5 | note | Shared, `OrderLimits` | `PricePrecision`, `PriceScale` and `MaxPrice` repeat the values of `VolumeLimits.ListPricePrecision`, `ListPriceScale` and `MaxListPrice`, while one generalized check is meant to serve both prices. The plan does not say which constants that check uses, so the two sets can drift apart. | `VolumeLimits.cs`; `SyncCommandValidator.IsListPriceValid`. | Use one set of price limits for both, or pass the limits to the check. |

## Previous findings
_N/A._

## Maintainer questions
**1. A volume is ordered, then set to `NotOwned` by hand, and then its order item is cancelled. What status does it get?** With Q3 = B the item stays open when the status is changed by hand, so this can happen.
- A: it stays `NotOwned`. Cancelling only changes volumes that are still `Ordered`; what the user chose last is kept.
- B: it becomes `Wishlist`, as 7.1 says literally. Cancelling always has the same effect, but it overrides the user's choice, and the volume shows up as wanted.
- Recommendation: **A**.

**2. Can an order item that is already delivered be cancelled, for example because the book was sent back?**
- A: no, the command is rejected. To record a return, the user first sets the volume back to `Ordered`, which reopens the item (Q3), and then cancels it. This does not work if the volume was set to another status in between; the item then stays delivered.
- B: yes. The item counts as cancelled and the volume goes back to `Wishlist` and loses its date of receipt. A return takes one step, but a mistaken tap removes a volume from the collection, and a cancellation cannot be undone.
- Recommendation: **A**.

## Checked
- Coverage: compared scope and acceptance criteria of #24 with the plan's table. The existing tests it names exist (`SeriesFilterTests.MissingVolumesAreFound`, `VolumeReceiptTests`, `StatusChangeMaintainsReceivedAt` in both projects, `MigrationsMatchModel`). Leaving the pre-order derivation to #27 is stated and reasoned: #27 is open, depends on #24 and has the rule and its unit tests in scope.
- Dependencies: #15 and #18 are closed; #24 has no comments.
- Premise: read the command handlers, `SyncCommandExecutor`, `ChangeFeedService`, `CommandProjection`, `CollectionState`, `CollectionStore`, `SyncCommandValidator`, `VolumeReceipt` and `TsundokuDbContext`. The described patterns, the clock use, the cursor maximum, the two `CollectionState` constructors and the hand-built handlers in `SyncCommandExecutorTests` are as stated. No page sends a command that can get one of the new errors.
- Maintainer answers: Q1 to Q5 are folded in as recorded in `00-lead.md`.
- Concept: compared 6.1, 6.2, 7.1, 9 and 10 with the planned concept changes; see finding 1.
- Conventions: entities derive from `EntityBase`, no owned types or cascades, explicit tombstones, triggers created and dropped by hand as in `AddCollectionEntities`, no new environment variable, no UI text. `VersioningInterceptorTests.EverySynchronizedTableHasChangeSequenceTrigger` covers the new tables.
- Versions: one save per command on the server and one `Change` per entity on the client raise versions equally, also when a volume is twice in one order or already `Ordered`.
- Tests: ran the serialization claim in a scratch project outside the repository. With a list of records, `Equals` fails after a round trip; `Assert.Equivalent(strict: true)` passes and detects a changed ID, price and date, but not a changed order of the items.
- `EveryCommandTypeIsHandled`: the six new commands fit with one command per type and without a conflict.
- Simplicity: one command for an order with its items is justified by the transaction per command; `OrderItemUpdater` has three calling handlers. See finding 5.
- Docker is not available (`docker info` fails), so no integration test was run.
- The prompt carried no intended solution or hoped-for verdict.

## Follow-up candidates
_None_ beyond those in `02-planner.md`.
