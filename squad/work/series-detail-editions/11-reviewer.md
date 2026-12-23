Role: reviewer
Commit: 4ac681c0849d1572d31929da41cd18ce45ec07c2
Verdict: #21: pass; #23: pass

The prompt carried no solution, cause or hoped-for verdict.

## #21

### Scope

Head 4ac681c, base `origin/main` (904b137), which is fully merged. Reviewed is the delta against 100d6c6:

- repair round 2 (1dc99f0), in full, because it now covers the whole page instead of the one confirmation. This wider scope is a decision in `00-lead.md`;
- the merge of `origin/main` (3ac3b5a): the conflicts and what both sides touch. The content of main itself was not reviewed;
- the reported load failure (da9ba42), in full. It is new behavior outside the previous findings, also a decision in `00-lead.md`.

The diff is what `08-implementer.md`, `09-implementer.md` and `10-implementer.md` describe.

### Findings

_None._

### Previous findings

- #1: closed in `07-reviewer.md`; `RunningRequestBlocksFurtherCommands` is unchanged since.

### Follow-up candidates

_None._

## #23

### Scope

As for #21.

### Findings

_None._

### Previous findings

- #2: closed, also after the confirmation lost its own delay and uses the lock of the page. `DoubleTapDoesNotDeleteEdition` fails without the lock. The double taps on "Delete edition" were not measured in the browser again.
- #3: closed. In the browser, a double tap on "Cancel" sent nothing in any combination. The build of repair round 1, measured with the same script, created a volume in 5 of 6.

### Follow-up candidates

_None._ The candidate "edit and delete a series" is already in `00-lead.md`.

## Whole run

### Checked

**Browser:** Chromium, published client of this head, stubbed `/api` that applies the commands, touch, second tap at the same point after 150 ms, two editions, first one with 12 volumes. One position per case, in each of these: en 390 x 844, 360 x 740, 430 x 932; de 430 x 932, 768 x 1024, 320 x 700.

| Case | Result in all six |
|---|---|
| Double tap on a series in the merged overview, at three heights of the entry | Nothing sent |
| Double tap on "Cancel" of the confirmation, the edition form and the range form | Nothing sent |
| Double tap on a status in the selection bar | One request, only `SetVolumeStatusCommand` |
| Double tap on "Try again" after a lost answer | The same command once more, nothing else |
| Double tap on the enabled red button | One `DeleteEditionCommand` |
| Two deliberate taps on "Add volume N", one after the other | Volumes 13 and 14 |
| Typing into the edition form while the lock ends | Text and focus stay; Enter saves the text |
| `/series/{id}` opened while the server reports an error | Message and "Try again"; after the server is back, "Try again" loads the page with its volumes |
| Overview, series page and load failure | No horizontal scrolling, no error in the console |

**Mutations** in a copy, `SeriesDetailPage*` tests (56):

| Mutation | Failing tests |
|---|---|
| No lock check in `SubmitAsync` | 13 |
| Lock ends with the rendering instead of after one second | 13 |
| `IsLoaded` and `HasLoadFailed` removed from `GetControls` | `TapOnReloadDoesNotAddVolumeWhenCollectionArrives` |
| Load failure not shown while the series is unknown | `LoadFailureOffersReload` |

The unchanged tests ran ten more times in a row without a failure.

**Merge:** all keys of both sides exist once per language, no renamed key or type name is left, and the files of the overview are identical to main.

**Tests:** existing tests only got a wait for the end of the lock; no assertion was weakened or removed.

**Documentation:** `docs/concept.md` section 10 and `docs/architecture.md` agree with the lock, `docs/architecture.md` also with the load failure. No `TODO` and no issue number in source.

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 329 file(s) need formatting.` |
| `dotnet build -c Release --no-incremental` | `Build succeeded.`, `0 Warning(s)`, `0 Error(s)` |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Client 351 passed, server 230 passed, 0 failed, 0 skipped |

- The integration tests did not run, because Docker is not available here. The server is unchanged against `origin/main`.
- The browser script and the mutated copy are outside the repository.
