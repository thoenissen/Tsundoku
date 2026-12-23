Role: implementer
Commit: 1dc99f021efe850df876656408bdf54339fe8007
Verdict: done

Repair round 2 for finding #3 of `07-reviewer.md`. Everything not named here is unchanged since `06-implementer.md`. The prompt carried no solution, cause or hoped-for verdict. `Series` stands for `src/Tsundoku.Client/Features/Series`.

## #21

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Volumes/VolumeSelectionBar.razor(.cs)`, `Series/AddVolumesForm.razor(.cs)` | Status buttons and "Add" are disabled while commands are locked | Finding #3 |

The lock itself is described under #23.

### Deviations from the plan

See #23.

### Tests

See #23.

### Repairs

_N/A._

### Follow-up candidates

_None._

## #23

### Changes

| File | What changed | Criterion |
|---|---|---|
| `Series/SeriesDetailPage.razor(.cs)` | One lock for all new commands: for one second after a rendering that replaced controls, `SubmitAsync` sends nothing | Finding #3 |
| `Series/EditionSection.razor(.cs)`, `EditionForm.razor(.cs)` | "Add volume N" and "Save" are disabled while commands are locked | Finding #3 |
| `Series/DeleteEditionConfirmation.razor(.cs)` | Uses the lock of the page; its own delay of repair round 1 is removed. It behaves as before | Finding #3 |
| `docs/concept.md` section 10, `docs/architecture.md` | Describe the lock | Finding #3 |
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests.cs` | See below | Finding #3 |

The page compares a state after each rendering (`GetControls`): series, whether it exists, open form and its edition, selection mode, message. Any change of it starts the lock anew.

### Deviations from the plan

Visible to the user:

- "Add volume N", "Save", "Add" and the status buttons are disabled for one second after the controls were replaced, as the red button already was. "Cancel", the buttons that open something, and "Try again" work at once.
- The same applies for the first second after the page is opened. This goes beyond a swap within the page: `AddSeriesPage` navigates here after saving, and "Add volume N" can appear under that finger as well. The lead can overrule it; in that case only the first rendering has to be excluded.

### Places checked

Browser: Chromium, published client, touch, second tap at the same point after 150 ms, two editions, first one with 12 volumes. "Before" is the build of repair round 1 (en and de; 390 x 844, 360 x 740, 430 x 932, 768 x 1024), "after" is this repair (additionally 320 x 700 and 1280 x 800). The numbers count double taps that sent an unwanted command. The bar was measured at seven scroll positions, the others at up to two.

| Tap | Replaced by | Before | After | Test in `SeriesDetailPageTests` |
|---|---|---|---|---|
| "Cancel" of the delete confirmation | Actions of the edition | 10 of 16 | 0 of 24 | `DoubleTapOnCancelDoesNotAddVolume` |
| "Cancel" of the edition form | Actions | 0 of 16 | 0 of 24 | same |
| "Cancel" of the range form | Actions | 0 of 16 | 0 of 24 | same |
| "Cancel" of "Add edition" | Actions | not measured | not measured | same |
| "Cancel" of the selection bar | Page below the bar | 0 of 56 | 0 of 84 | same |
| Status in the selection bar | Page below the bar | 11 of 56 | 0 of 84 | `DoubleTapOnStatusDoesNotAddVolume` |
| "Try again" | Page below the bar | 10 of 56 | 0 of 84 | `DoubleTapOnTryAgainDoesNotAddVolume` |
| "Save" of the edition form | Actions | 0 of 16 | 0 of 24 | `DoubleTapOnSaveDoesNotAddVolume` |
| "Add" of the range form | Actions | 0 of 16 | 0 of 24 | none of its own; the form closes in the same code as "Save" |
| Red button of the confirmation | Next edition moves up | 0 of 16 | 0 of 24 | `DoubleTapOnConfirmationDoesNotAddVolume` |
| "Delete edition" | Confirmation | see `06-implementer.md` | not measured again | `DoubleTapDoesNotDeleteEdition` |
| "Edit edition", "Add several volumes" | Form | 0 of 32 | 0 of 48 | `DoubleTapOnOpeningButtonDoesNotSave` |
| "Add edition" | Form | 0 of 12 | 0 of 16 | none of its own; same form component |
| "Select volumes" | Tiles and selection bar | 0 of 16 | 0 of 24 | `DoubleTapOnOpeningButtonDoesNotSave` |
| Link on another page that opens this one | Whole page | 6 of 6 | 0 of 8 | `DoubleTapThatOpensPageDoesNotAddVolume` |

Checked in the code and left as they are:

- **"Add volume N":** the button stays and only its number changes, so it is not locked; several deliberate taps must stay possible. The existing guard covers the time until the answer. A double tap whose second tap comes after the answer adds two volumes.
- **"Select all" and the selection of a tile:** they replace nothing.
- **"Try again" appearing under the finger:** it sends the same commands again, which the server applies once.
- **Second tap on a volume tile:** in some positions it opens the volume page, which changes no data. The same was reported in `07-reviewer.md`.
- **"Cancel" and opening buttons appearing under the finger:** they send nothing, and what they open is locked again.

### Tests

- New: the seven methods named in the table except `DoubleTapDoesNotDeleteEdition` (11 cases). All 11 failed before the fix. `DoubleTapOnCancelDoesNotAddVolume` also checks 1 ms before the end of the lock, and that two taps afterwards add two volumes without a new wait.
- Existing tests now wait for the end of the lock after the page was opened and before they send from a form or the selection bar. Their assertions are unchanged. In `UnansweredCommandsAreRepeated` the wait also makes sure that the check for unanswered commands is tested, not the lock.
- Mutations in a copy: without the check in `SubmitAsync` 12 cases fail; with the form, the selection or the message removed from `GetControls` 8, 2 and 1 cases fail; with 900 ms instead of one second 6 cases fail.
- `Tsundoku.Client.Tests` ran 25 times in a row without a failure.

### Repairs

- **#3: fixed.** The lock is in the one method through which all new commands go and does not depend on the layout. It starts after the rendering, so a slow rendering does not use it up.

### Follow-up candidates

_None._

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 322 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 305 passed, server 230 passed, 0 failed, 0 skipped |

- Integration tests did not run, because Docker is not available here. The server is unchanged.
- The browser script and the mutated copy are outside the repository.
