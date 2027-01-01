Role: implementer
Commit: 75c604557e3b6d4ad6bf8e411505e5263c11fd73
Verdict: done

Repair round 2 for #33, notes 4 and 5 of `06-reviewer.md`.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/Metadata/VolumeNumberParser.cs` | The second number of a range or list can have a marker (`Band`, `Bd.`, `Vol.`, `Volume`) in front of it, also behind a comma; holds `MarkerPattern` | series and volume number |
| `src/Tsundoku.Server/Features/Metadata/VolumeTitleParser.cs` | Uses `MarkerPattern` of `VolumeNumberParser`; the pattern itself is unchanged | series and volume number |
| `tests/Tsundoku.Server.Tests/Features/Metadata/VolumeNumberParserTests.cs`, `VolumeTitleParserTests.cs` | Cases for note 4 | series and volume number |
| `docs/architecture.md` | The exception for `Box` in the description of `VolumeTitleParser` | documentation |

## Deviations from the plan

_None._ The comma goes beyond the wording of note 4 ("connecting word or sign"): `Vol. 1, Vol. 2` gives no number, as `1, 2` already did.

## Tests

- `VolumeTitleParserTests.NoVolumeIsInvented`: `Abby Band 1 und Band 2`, `One Piece Box: Band 1 + Band 2`.
- `VolumeNumberParserTests.NoNumberIsInvented`: `Bd. 1-Bd. 3`, `Vol. 1, Vol. 2`.
- All four failed before the change with the number 1 (4 failed, 44 passed of the two classes) and pass now.

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 604 file(s) need formatting.`
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 468 passed, client 1169 passed, 0 failed.
- Docker is not available, so the integration tests did not run. The change was not run against live titles.

## Repairs

| Finding | State | How |
|---|---|---|
| 4 | fixed | Optional marker in `NumberExpression` |
| 5 | fixed | Two sentences in `docs/architecture.md`, including the consequence for a real box |

Not changed: `Band 1 / Band 2` with a space in front of the slash still gives 1, like `1 / 2`, because `Parse` cuts at ` /` as the plan says. This follows from the code; it was not run.

## Follow-up candidates

_None_ beyond those of `01-planner.md`.
