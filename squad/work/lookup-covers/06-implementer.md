Role: implementer
Commit: d8955b7
Verdict: done

Repair round 1, finding 1 of `05-reviewer.md`. Only tests changed.

## #125

### Changes
| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Client.Tests/Features/Scan/ScanPageAssignmentTests.cs` | New theory `RescanDuringCoverChangesNothing` and its helper `HoldCoverAnswer` | none directly; protects the order `VolumeAssigner.SendAsync` and `docs/architecture.md` promise |

### Deviations from the plan
_None._ The finding suggests two cases. The theory has four: the cover is stored or not, and the answer arrives or is lost. An answer without a stored cover is a rejection with `CoverNotFound`.

### Tests
In every case the answer to `SetVolumeCover` is held back and the same ISBN is scanned again:

- Until the answer, no further command is sent, the volume has the ISBN but is not received, the result says that the ISBN is being assigned, and there is no receipt.
- Afterwards the volume is received exactly once. The result shows `IsbnAssignment.CoverMissing` exactly if the cover was not stored.

Proof that the test protects the behavior. Each change was made temporarily in `VolumeAssigner.SendAsync`, run with all client tests, and reverted without being committed:

| Broken behavior | Result |
|---|---|
| `EndAssignment` moved in front of `SetVolumeCover` | all 4 cases fail, the other 1295 tests pass |
| `CoverMissing` only reported if the image could not be stored, so not after a rejected or lost `SetVolumeCover` | the 2 cases without a stored cover fail, the other 1297 tests pass |

### Repairs
- Finding 1: `fixed` with the theory above. The production code was right and is unchanged.

### Follow-up candidates
_None._

## #126
No finding and no change.

## Whole run

### Checks run
| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | `0 of 640 file(s) need formatting.`, exit code 0 |
| `dotnet build -c Release` | 0 warnings, 0 errors |
| `dotnet test -c Release --filter "Category!=Integration"` | client 1299 passed, server 493 passed, 0 failed |

The integration tests were not run again: Docker is not available, and neither production code nor server tests changed. CI runs them. The layout check was not repeated for the same reason.
