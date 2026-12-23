Role: reviewer
Commit: 250feb779ada26ef5c4f1fac472fdeaebecf98c8
Verdict: #21: pass; #23: findings

The prompt carried no solution, cause or hoped-for verdict.

## #21

### Scope

Full review of 250feb7 against `origin/main` (6f1e290). The implementer's handover names f5476b3; the commits after it change only `squad/work/`.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | note | `tests/Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests.cs`, `RunningRequestBlocksFurtherCommands` | The test awaits the second click before it releases the answer. Without the guard in `SubmitAsync` the second request waits behind the first one (`SyncService` sends in order), so the test never ends instead of failing. With the guard removed, the test process was still running after ten minutes and had to be killed. `UnansweredCommandsAreRepeated` fails properly in the same case, so the regression would be noticed | Keep the task of the second click, release the answer, then await both clicks and assert the number of requests |

### Previous findings

_N/A._

### Checked

- **Criteria:** the status of several volumes across editions is changed in one request (`StatusOfSelectedVolumesIsChangedInOneRequest`, repeated in a browser). The other scope items each have a test that asserts them.
- **Phone:** measured again in Chromium with the published client and stubbed `/api`, light and dark, 100 volumes, a 200-character label and a long title. No horizontal scrolling at 320, 390 and 1024 pixels, also in selection mode and with the message for unanswered commands. Smallest tile 79 x 64 at 320 and 75 x 64 at 390. The selection bar ends at 628, the navigation starts at 636.
- **Unanswered commands:** in the browser, "Try again" sends the identical commands, and the bar disappears afterwards.
- **Mutations:** in a copy outside the repository, each of these made at least one test fail: outcome of an earlier visit not ignored, form of a deleted edition kept open, validation removed, editions not ordered, selection not reset for another series, no subscription to `CollectionStore.Changed`. For the guard against a second request see #1.
- **Plan:** the deviations are listed and justified; notes 1 to 5 of the plan review are handled.

### Follow-up candidates

_None._

## #23

### Scope

As for #21.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 2 | blocking | `src/Tsundoku.Client/Features/Series/EditionSection.razor`, branch `SeriesDetailEditor.DeleteEdition`; `.form__actions` in `app.css` | A double tap on "Delete edition" can delete the edition with all its volumes, although the user never saw the confirmation. The confirmation replaces the actions in place, and depending on width, language and scroll position its red button appears exactly under the finger. The scope of the issue demands a confirmation, and the page itself says that the deletion cannot be undone. Measurements below | Make sure that the tap that opens the confirmation cannot also confirm it, independent of the layout. Moving the button alone is not enough, because the shorter page also shifts the scroll position. A rule in code can be tested with bUnit, for example ignoring a click that belongs to a double click (`MouseEventArgs.Detail`) or one that follows the opening too closely |

Measurements for #2 (Chromium, published client, edition with 100 volumes, tap on the center of "Delete edition", second tap at the same point 150 ms later). "Positions" are scroll positions in steps of 24 pixels at which the red button was under the pointer after the first tap:

| Language, viewport | One edition | Two editions, first one tapped |
|---|---|---|
| en, 390 x 844 | 3 of 27 | 11 of 27 |
| en, 360 x 740 | 3 of 23 | 12 of 23 |
| de, 320 x 700 | 3 of 21 | 11 of 21 |
| de, 768 x 1024 | 2 of 37 | 2 of 37 |

- In each of these eight cases a real double tap at the first such position sent one `DeleteEditionCommand`, and the edition was gone. Example: en, 390 x 844, two editions, "Delete edition" of the first one at y = 480.
- No overlap was found in the other combinations measured: de at 360, 390, 412 and 1280; en at 320, 412, 768 and 1280.
- `EditionIsDeletedAfterConfirmation` cannot notice this, because it looks up the buttons by text and bUnit has no layout.

### Previous findings

_N/A._

### Checked

- **Criterion:** several editions with independent volume lists (`EditionIsAddedWithVolumes`, `EditionsHaveOwnVolumeGrids`, `EditionIsDeletedAfterConfirmation`).
- **Conflicts:** an update is based on the version with which the form was opened; using the current version instead makes `EditIsBasedOnVersionShown` fail.
- **Shared fields:** element IDs and behavior of `/series/new` are unchanged. The assertions of the `AddSeries*` tests are untouched; only the stubbed server was moved, and it now recognizes repeated commands by `CommandId`, as the real one does. No old resource key or type name is left.

### Follow-up candidates

_None._ The candidate "edit and delete a series" is already in `00-lead.md`.

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 321 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `Build succeeded.`, `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 293 passed, server 230 passed, 0 failed, 0 skipped |

- The integration tests did not run, because Docker is not available here. The server is unchanged, and none was added or changed.
- Conventions, both languages, `docs/concept.md` section 10 and `docs/architecture.md` agree with the change. No server change, migration, setting or dependency. No `TODO` and no issue number in the changed source files.
- The browser scripts and the mutated copy are outside the repository.
