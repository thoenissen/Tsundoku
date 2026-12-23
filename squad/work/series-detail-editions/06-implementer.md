Role: implementer
Commit: e047d9bf1aae729128c84a4b3771963f5b458696
Verdict: done

Repair round 1 for findings #1 and #2 of `05-reviewer.md`. Everything not named here is unchanged since `04-implementer.md`.

## #21

### Changes

| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests.cs` | `RunningRequestBlocksFurtherCommands` awaits both clicks after the answer is released | Finding #1 |

### Deviations from the plan

_None._

### Tests

- With the guard in `SubmitAsync` disabled temporarily, `RunningRequestBlocksFurtherCommands` fails after 129 ms instead of hanging; `UnansweredCommandsAreRepeated` fails as well. The guard is restored.

### Repairs

- **#1: fixed.** The stubbed server waits for a release and then answers each request with the results of its own commands, so a second request ends as well and is counted.

### Follow-up candidates

_None._

## #23

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Series/DeleteEditionConfirmation.razor(.cs)` | New: the confirmation, moved out of `EditionSection`, with a delay | Finding #2 |
| `src/Tsundoku.Client/Features/Series/EditionSection.razor` | Uses it | Finding #2 |
| `docs/concept.md` section 10 | The confirmation is locked for a moment | Finding #2 |
| `SeriesDetailPageTests.cs` | See below | Finding #2 |

### Deviations from the plan

- Visible to the user: the red button is disabled for the first second after the confirmation opens. "Cancel" works at once.

### Tests

- New: `DoubleTapDoesNotDeleteEdition`. Before the fix it failed, because the second click had sent a `DeleteEditionCommand`. It also covers 1 ms before the end of the delay and that the delay starts anew when the confirmation is opened again.
- `EditionIsDeletedAfterConfirmation` lets the delay pass before it confirms; its assertions are unchanged. The page tests use a `FakeTimeProvider`, so no test waits.

Browser (Chromium, published client, touch taps, one edition with 100 volumes and one with 1, first edition tapped, second tap at the same point 150 ms after the confirmation was visible, scroll positions in steps of 24 pixels):

| Language, viewport | Positions with the red button under the finger | Delete commands after all double taps | Delete commands after one tap that waited for the button |
|---|---|---|---|
| en, 390 x 844 | 12 of 28 | 0 | 1 |
| en, 360 x 740 | 11 of 23 | 0 | 1 |
| de, 320 x 700 | 12 of 22 | 0 | 1 |
| de, 768 x 1024 | 2 of 35 | 0 | 1 |

### Repairs

- **#2: fixed.** The deletion can be confirmed one second after the confirmation was rendered, independent of the layout. The handler checks this as well, not only the `disabled` attribute. The delay starts after rendering, so a slow rendering does not use it up.

### Follow-up candidates

_None._

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 323 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 294 passed, server 230 passed, 0 failed, 0 skipped |

- Integration tests did not run, because Docker is not available here. The server is unchanged.
