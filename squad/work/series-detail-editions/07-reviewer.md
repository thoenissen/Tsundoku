Role: reviewer
Commit: 100d6c65e2cb735d8cd8e58b558d1a73365c2bce
Verdict: #21: pass; #23: findings

The prompt carried no solution, cause or hoped-for verdict.

## #21

### Scope

Repair delta 250feb7..100d6c6 and what it reaches; base `origin/main` (6f1e290). The delta is what `06-implementer.md` describes. For #21 it changes one test.

### Findings

_None._

### Previous findings

- #1: closed. With the guard in `SubmitAsync` removed in a copy, `RunningRequestBlocksFurtherCommands` and `UnansweredCommandsAreRepeated` fail, and the run ends after seconds.

### Follow-up candidates

_None._

## #23

### Scope

As for #21. The repair stays within finding #2: a new component for the confirmation, its tests, one sentence in the concept.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 3 | blocking | `src/Tsundoku.Client/Features/Series/EditionSection.razor`, change from `DeleteEditionConfirmation` back to `.edition__actions` | A double tap on "Cancel" in the delete confirmation creates a volume. The first tap closes the confirmation, the actions return in place, and "Add volume N" is then under the finger; it sends at once. Example: en, 390 x 844, edition with volumes 1 to 12, "Delete edition", double tap on "Cancel" (150 ms): one `CreateVolumeCommand` with number 13. The volume is stored for all users, and no page can delete a single volume (`DeleteVolumeCommand` is used by no page, `/volumes/{id}` is a placeholder). Measurements below | A tap that closes the confirmation must not also trigger the action that appears in its place, independent of the layout. Several deliberate taps on "Add volume N" must stay possible, so only the moment after the change matters. Testable with bUnit and the existing `FakeTimeProvider`: cancel, click "Add volume N" at once, expect no request; after the delay expect one |

The defect was already there at 250feb7 and was missed in `05-reviewer.md`; the repair did not cause it.

Measurements for #3 (Chromium, published client, touch, two editions, first one with 12 volumes, second tap at the same point after 150 ms, two scroll positions each):

| Viewport | en | de |
|---|---|---|
| 320 x 700 | nothing sent | nothing sent |
| 360 x 740 | volume created, 2 of 2 | nothing sent |
| 375 x 667 | volume created, 2 of 2 | nothing sent |
| 390 x 844 | volume created, 2 of 2 | nothing sent |
| 412 x 915 | volume created, 2 of 2 | nothing sent |
| 430 x 932 | volume created, 2 of 2 | volume created, 2 of 2 |
| 768 x 1024 | nothing sent | volume created, 2 of 2 |
| 1280 x 800 | nothing sent | nothing sent |

- With 100 volumes: 3 of 3 at en 390 x 844 and de 768 x 1024. The result depends on the line breaks of the question and the buttons, not on the scroll position.
- The same cause after confirming: de, 320 x 700, double tap on the enabled red button deleted the first edition and created volume 2 in the other one, in 1 of 2 cases. A rule limited to "Cancel" would not cover this.
- The other changes in place were measured the same way in all 16 combinations and sent nothing unwanted: opening and cancelling the edition form and the range form, saving an edition, adding a range, opening "Add edition" (phone widths only), starting the selection. In some positions the second tap opened a volume page, which changes nothing.

### Previous findings

- #2: closed.
  - Browser: 440 double taps on "Delete edition" (en 360, 390, 1280; de 320, 390, 768; first edition with 100 volumes, with and without a second one, at en 390 only with; second tap after 40 or 150 ms, at en 390 also 400 ms and with six times slower CPU). The red button was under the finger in many positions, and no command was sent. A tap that waited for the button sent one `DeleteEditionCommand` and the section disappeared.
  - Mutations in a copy: `DoubleTapDoesNotDeleteEdition` fails without the check in `ConfirmAsync`, without the `disabled` attribute, without both, and with a delay of 900 ms.
  - Closing the confirmation during the delay ends the delay; no error in the console of the browser.

### Follow-up candidates

_None._

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 322 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `Build succeeded.`, `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 294 passed, server 230 passed, 0 failed, 0 skipped |

- `SeriesDetailPageTests` ran eight more times in a copy without a failure, because it now depends on a stubbed clock.
- The integration tests did not run, because Docker is not available here. The server is unchanged.
- `docs/concept.md` section 10 agrees with the lock of the confirmation. The repair adds no UI text, setting, dependency or migration, no `TODO` and no issue number.
- The browser scripts and the mutated copies are outside the repository.
