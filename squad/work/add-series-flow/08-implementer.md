Role: implementer
Commit: c1846b1a28d6708db933dab6dffdd6d74b8d0a63
Verdict: done

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Series/AddSeriesPage.razor` | `#add-series-volume-count` is `type="text"` with `inputmode="numeric"` instead of `type="number"` with `min`, `max` and `step` | One flow |
| `tests/Tsundoku.Client.Tests/Features/Series/AddSeriesPageTests.cs` | New test | One flow |

## Deviations from the plan

The plan names `type="number"` for the number of volumes. What a user sees changes slightly: desktop browsers show no arrows at the field, and a number outside 0 to 500 is reported by the page's localized text instead of the browser's message. Phones still show the numeric keyboard. The deviations of `06-implementer.md` stay valid.

## Tests

`AddSeriesPageTests.UnreadableVolumeCountIsNotSentWithoutCover` asserts the type of the field, and that `1e` followed by "Create without cover" shows the error, keeps the text and sends no command. Before the fix it failed on the type (`Expected: "text"`, `Actual: "number"`). bUnit passes any text to the page, so the assertion of the type is the part that guards against the finding.

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 305 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 229 passed, server 230 passed, none failed.
- Integration tests: not run, because Docker is not available; no server code changed in this round.
- Browser: the published client in headless Chromium with stubbed `/api` answers and the cover `PUT` answered with `502`, then the number of volumes typed and a button pressed:

| Typed | Button | Result |
|---|---|---|
| `1e` | "Create without cover" | Error at the field, nothing sent |
| `1e` | "Try again" | Error at the field, nothing sent |
| `1.5`, `-1` | "Create without cover" | Error at the field, nothing sent |
| `501` | "Try again" | Error at the field, nothing sent |
| `2` | "Create without cover" | Series, edition and volumes 1 and 2 sent, series opened |
| empty | "Create without cover" | Series and edition sent, series opened |

## Repairs

- Finding 1 of `07-reviewer.md`: `fixed`. The entered text always reaches the check in `AddSeriesInput`, whichever button is pressed.

## Follow-up candidates

_None_ beyond those of `06-implementer.md`.
