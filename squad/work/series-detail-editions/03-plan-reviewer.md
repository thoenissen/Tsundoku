Role: plan-reviewer
Commit: bf222e6631492de4d208d2cd0451f7dada84350c
Verdict: approve

No blocking finding for #21 or #23. The notes are optional; #1 and #2 are the ones most worth picking up during implementation. The prompt carried no solution, cause or hoped-for verdict.

## #21

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Approach, `SeriesDetailPage`: state of open forms | If another user deletes the edition whose form is open, its section and the form disappear, but `_editor` and `_editorEditionId` stay set. "The other actions are hidden meanwhile" then hides every action, and no Cancel is left; only leaving or reloading the page helps. Selection is protected against this case (intersection with the store), the form is not. Applies to `AddVolumes` here and to `EditEdition` and `DeleteEdition` in #23 | The plan treats changes arriving under an open form as a supported state (`EditIsBasedOnVersionShown`). Today a pull from elsewhere is rare (`MainLayout` pulls once, `CommandDispatcher` after a dispatch), but #40 makes it routine | Derive the effective form from the store, as for the selection: a form of an edition that no longer exists counts as closed. Add a test that pulls the deletion while a form is open and expects the actions to be back |
| 2 | note | Tests, `CollectionStoreTests` and all page tests with two editions | "By `Id`, so by creation" only holds between different milliseconds. `SyncTestData.CreateEdition` uses `Guid.CreateVersion7()`, so two editions created one after the other in a test have a random order. A test that takes "the first section" as the first edition created would fail at random | Measured with SDK 11.0.101: of 1000 pairs created back to back, the later ID sorted first in 492 | Compare with the IDs sorted, find a section by its edition, or create the IDs with explicit, different timestamps. In the app itself editions are created seconds apart, so the ordering is fine there |
| 3 | note | Approach, `OnParametersSet` | The reset for a changed `Id` does not cover a dispatch that is still running. Its result would arrive after the reset and set problem, unconfirmed commands and closed form on the page of the other series | `DispatchAsync` step 3 writes this state after the `await`; the plan resets only selection, form, problem and unconfirmed commands | Ignore the result for the page state if the `Id` has changed since the dispatch |
| 4 | note | Tests | Described behavior without a named test: the guard against a second dispatch while busy, which the plan itself says the `disabled` attribute cannot replace; the problem `NotSaved`; the number format of the German culture (`2,5`), where the named case `2.5` also passes with the invariant culture | `UnansweredCommandsAreRepeated` checks disabled controls after an answer is lost, not a second click during a running request. `NotSaved` is reachable: a name containing a null character passes `IsNameValid` but not `SyncCommandValidator` | Hold the answer back with `Server.RespondAsync` (as in `AddSeriesPageTests.LeftPageDoesNotNavigate`), click twice, expect one request. Put a German case into the `CultureCollection`, as `AddSeriesPageCultureTests` does |
| 5 | note | Approach, `wwwroot/css/app.css` | Status color of icon and border is specified against the normal tile only. A selected tile is filled with `--color-primary`, where the same colors need not be visible | The plan demands 3:1 "to the tile" and separately fills the selected tile; the manual layout check does not list contrast | Let icon and border use `--color-on-primary` while selected, and add the contrast to the manual check in both themes |
| 6 | note | Approach, statuses in the bar; Concept | Offering `Ordered` follows the literal scope ("bulk status change"), but the concept only describes how an order sets it, and the plan adds the sentence that any status can be set. The maintainer may not notice this in the answers given so far | Concept 7.1: "Adding a volume to an order sets it to `Ordered`"; "without an order" is stated for `Received` only. `SetVolumeStatusCommand` and the server accept every status | No change to the plan. Name it in the `Review notes` of the pull request |

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- **Coverage:** both functional criteria and all five scope items are mapped to named tests. The phone layout cannot be asserted by bUnit; a manual measurement with stated widths and sizes is reasoned, and Chromium and Playwright exist at the named paths. At 320 pixels the content is 288 pixels wide, which fits four columns of 4rem.
- **Premise:** read `CollectionStore`, `CommandDispatcher`, `SyncService`, `CommandProjection`, `SyncCommandValidator`, `SyncCommandExecutor`, `VolumeCommandHandler`, `AddSeriesPage` and the test infrastructure. Confirmed: editions are unordered today; the server does not check for duplicate volume numbers; repeating the same instances is recognized by `CommandId`; the stub in `AddSeriesPageTests` compares entity IDs; setting the current status again is harmless and keeps `ReceivedAt`; `PageTests` stays valid with an empty store. #19 is closed.
- **Label instead of number:** matches the documentation of `Volume.Label` ("Text displayed instead of `Number`").
- **Concept:** sections 6, 7.1, 9 and 10. Changes are listed; the page is not online-only according to section 9. See #6.
- **Conventions:** feature folders, reading only from the store, writing only through the dispatcher, no inline styles, texts in both languages. No model change, so no migration.
- **Tests:** they assert requests, IDs, versions and resulting tiles. No behavior depends on the database.
- **Simplicity:** no new dependency, service or setting. "Select all" per edition was part of the option the maintainer chose (`01-planner.md`, question 1).
- **Open questions:** the answers in `00-lead.md` are folded in without change of meaning.

### Follow-up candidates

_None._

## #23

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 7 | note | Approach, `EditionForm`; Tests | The language preselected when adding an edition has no named test, and the plan does not say where the choice lives, so the expression in `AddSeriesPage.Select` would be copied | `AddSeriesPageCultureTests` covers `/series/new` only | Keep the choice in one place used by both pages, and cover the series page in the `CultureCollection` |

#1 also applies to the forms for editing and deleting an edition.

### Previous findings

_N/A._

### Maintainer questions

_None._

### Checked

- **Coverage:** adding with volumes, editing all four values, deleting after confirmation and independent volume lists each have a named test. `SyncCommandApiTests.DeletingEditionDeletesVolumes` and `CreateAndUpdateStoreEveryValue` exist, and the first one covers the server side of the criterion.
- **Premise:** `EditionCommandHandler.DeleteAsync` removes the volumes explicitly and `CommandProjection.DeleteEdition` mirrors it; `UpdateAsync` replaces all four values and reports an outdated `BaseVersion` as conflict. Taking the version at opening is therefore right.
- **Concept:** a later change to a deleted edition is rejected (section 9), which the plan reports. The limit of 500 and the soft delete match sections 6.1 and 10.
- **Conventions:** no nested types, no `window.confirm`, no new route. The renamed resource keys are used only in `AddSeriesPage.razor`; `KeysUsedInComponentsExist` would find a forgotten one.
- **Tests:** unchanged assertions of the `AddSeries*` tests are a suitable proof for the extracted fields, because these tests address the element IDs and texts.
- **Simplicity:** sharing the fields and the command creation is smaller than a second copy.
- **Open questions:** the answer about the place of the forms is folded in.

### Follow-up candidates

- The planner's candidate (edit and delete a series in the app) is plausible: `UpdateSeriesCommand` and `DeleteSeriesCommand` are used by no page, and no title of the open issues covers it.

## Whole run

- Nothing was built or tested in this review apart from the measurement in #2; the planner's baseline was not repeated.
- The order (#21, then #23, with the rename to `EditionInput` first if wanted) fits the dependencies.
