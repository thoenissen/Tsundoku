Role: implementer
Commit: 0056483
Verdict: done

Repair round 1, findings 9 and 10 of `07-reviewer.md`.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Account/SignOutForm.razor.cs` | `_isSigningOut` is reset in a `finally` after the form was posted; comments corrected | Logout removes local data, #9 |
| `tests/Tsundoku.Client.Tests/Features/Account/SignOutFormTests.cs` | See *Tests* | #9 |
| `docs/architecture.md` | Paragraph moved, text unchanged | #10 |

## Deviations from the plan
None new; those of `06-implementer.md` still apply, except that the button can now always be used again after posting, not only after a `JSException`.

## Tests
`FailedSubmissionCanBeRepeated` became the theory `SignOutCanBeRepeated`. It keeps the failing submission as one case and adds a successful one. Before the fix, the new case `isSubmissionFailing: False` failed and the other 6 tests of the class passed. `SecondTapIsIgnored` is unchanged and passes: a second tap while the data is being removed still posts nothing.

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 649 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 493 passed, client 1336 passed, 0 failed
- Integration tests did not run, because Docker is not available. This round changes no server code.
- Chromium check with the republished client: all steps, 84 passed, 0 failed.

The script `/tmp/claude-0/s/233473451127/scratchpad/check.js` has a new part, "Step 5, stopped sign-out", for both buttons: the server holds the `POST` back, loading is stopped, and the button is clicked again.

| Client | Result of the new part |
|---|---|
| Before the repair (`publish-r0/`) | The second click sends nothing; the page stays on `/settings` |
| After the repair (`publish/`) | The second click signs out, the device is empty, no unhandled error |

The output of the full run is `check.log`, the screenshots are in `out/`, both in the directory of the script.

## Repairs
- #9: fixed as suggested. The guard now only covers removing the data and posting the form.
- #10: fixed. *Local store* now follows the paragraph on new command types.

Known behavior after a stopped sign-out: `LocalStore` saves nothing until the page is loaded again, as its documentation says. The open page keeps working from memory, and the next start with a connection loads and stores the whole collection. Without a connection, that start has no stored data.

## Follow-up candidates
_None._
