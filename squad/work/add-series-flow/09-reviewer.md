Role: reviewer
Commit: f699b9399ad1e2b0994241bd2d28493758d98eaf
Verdict: pass

## Scope

Head `f699b9399ad1e2b0994241bd2d28493758d98eaf`, base `origin/main`; repair delta against `bab3b1486c777d2d0cdc6df261d01390c66389be`. Outside `squad/work/` it changes `AddSeriesPage.razor` (one field and a comment) and adds one test, as `08-implementer.md` describes. The scope did not grow, so the rest of the change was not reviewed in full again. The prompt carried no intended solution or verdict.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings

- `#1`: `closed`. The field for the number of volumes is a text field, so every entered text reaches `AddSeriesInput.ParseVolumeCount`, whichever button is pressed. Confirmed in the browser, see below.

The deviation from the plan (`type="text"` instead of `type="number"`) is listed and justified by the finding. The limits of the removed `min` and `max` are enforced in code and covered by `InvalidInputIsNotSent`. No style and no document refers to the number field.

`UnreadableVolumeCountIsNotSentWithoutCover` guards the fix: run against the page of `bab3b14`, it fails on the type of the field (`Expected: "text"`, `Actual: "number"`), while the other 28 tests of the class pass. No existing test was changed.

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 305 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: `Build succeeded. 0 Warning(s) 0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client `Failed: 0, Passed: 229`; server `Failed: 0, Passed: 230`.
- Integration tests: did not run, because Docker is not available (`docker info` fails). The repair changes no server or shared code; CI runs them.
- Browser: the client published from clean exports of the head and of `bab3b14`, in headless Chromium with stubbed `/api` answers and the cover `PUT` answered with `502`. The script was the one already in the session's scratch directory; it was read before use.

| Typed | Button | Head | `bab3b14` |
|---|---|---|---|
| `1e` | "Create without cover" | Error at the field, nothing sent | Series and edition sent, no volumes, no error |
| `1e` | "Try again" | Error at the field, nothing sent | Nothing sent |
| `1.5`, `-1` | "Create without cover" | Error at the field, nothing sent | Same as head |
| `501` | "Try again" | Error at the field, nothing sent | Same as head |
| `2` | "Create without cover" | Series, edition, volumes 1 and 2 sent; series opened | Same as head |
| empty | "Create without cover" | Series and edition sent; series opened | Same as head |

## Follow-up candidates

_None_ beyond those in `00-lead.md`.
