Role: implementer
Commit: ab7f308
Verdict: #78: done; #83: done

Repair round 1 for the findings of `05-reviewer.md`. Everything else stands as described in `04-implementer.md`.

## #78

### Changes

| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests.cs` | One new test (cf4bbfa); no production code changed | Remove a cover |

### Deviations from the plan

_None._

### Tests

- New: `SeriesDetailPageTests.TapDoesNotRemoveCoverAssignedInMeantime`. The cover form is open and unlocked for a series without a cover; a pull brings version 2 with a cover. "Remove cover" appears disabled, a tap sends nothing and the cover stays. After the lock, a tap sends the command with base version 2.
- With `Series?.CoverImageId != null` temporarily removed from `GetControls`, this test failed (at the check that the button is disabled) and the other 526 client tests passed. The element was restored.

### Repairs

- Finding 1: fixed, by the test above.

### Follow-up candidates

_None._

## #83

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/wwwroot/css/app.css` | `.series-header` added to the rule `.series-title, .edition` with `overflow-wrap: anywhere` (ab7f308) | - |

### Deviations from the plan

_None._

### Tests

_None._ The change is CSS only. It was not checked in a browser.

### Repairs

- Finding 2: fixed, as suggested.

### Follow-up candidates

_None._

## Whole run

- `dotnet tool run reihitsu-format --check`: `0 of 356 file(s) need formatting.`
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --filter "Category!=Integration"`: client `Failed: 0, Passed: 527, Skipped: 0`; server `Failed: 0, Passed: 235, Skipped: 0`
- Not run: the tests with `Category=Integration`, because Docker is not available. This round changed no server code.
