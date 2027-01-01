Role: implementer
Commit: 61705a4f69ed1af4368eaabf8d7527fbc2b9ed99
Verdict: done

Repair round 1 for #33, findings 1 to 3 of `04-reviewer.md`.

## Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/Metadata/VolumeTitleParser.cs` | `Box` directly in front of a marked number no longer names a set; title and subtitle are checked as one text | series and volume number |
| `tests/Tsundoku.Server.Tests/Features/Metadata/VolumeTitleParserTests.cs` | Cases for finding 1 | series and volume number |
| `tests/Tsundoku.Server.Tests/Features/Metadata/DnbMetadataProviderTests.cs` | Three tests for findings 2 and 3; `CreateField` has an overload with the second indicator | publisher and release date |

## Deviations from the plan

- The plan counts every `Box` as a set. As finding 1 asks, `Box` followed only by separators or opening brackets and a marked number is now part of the series name. Consequence: a real box titled like `One Piece Box, Vol. 1` is read as volume 1 of `One Piece Box`; the title alone does not distinguish the two.

## Tests

- `MarkedNumberIsRead`: `Blue Box, Vol. 1`, `Blue Box (Band 12)`. `NumberInSubtitleIsRead`: title `Blue Box` with subtitle `Vol. 1`, which goes beyond the finding but has the same cause. All three failed before the change (`Actual: null`) and pass now.
- `NoVolumeIsInvented`: eight more titles that must stay without a number (`Box Set`, `Box-Set`, `Boxset`, `Sammelbox`, `Bundle`, `Box mit Band 24`, `Blue Box, Vol. 1-3`, `Blue Box, Vol. 1 Box Set`). They passed before and after the change.
- `OlderPublicationFieldIsUsed`, `OtherPublicationStatementIsIgnored`, `AnnouncedMonthOfOtherYearIsIgnored`: pass without a production change, because the behavior already existed. In a copy outside the repository each was seen failing with its mutation, and it was the only failing test of `DnbMetadataProviderTests`: `GetFields("999")` instead of `260`, no check of the second indicator, no comparison of the years.

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 604 file(s) need formatting.`
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 464 passed, client 1169 passed, 0 failed.
- Docker is not available, so the integration tests did not run. They were not run in another way in this round.
- The live Open Library still returns the title `Blue Box, Vol. 1` for 9781974734627. The changed provider itself was not run against it; the unit test covers this title.

## Repairs

| Finding | State | How |
|---|---|---|
| 1 | fixed | Lookahead in `SetExpression`, sharing the pattern of the marker with `MarkerExpression` |
| 2 | fixed | `OlderPublicationFieldIsUsed` |
| 3 | fixed | `OtherPublicationStatementIsIgnored`, `AnnouncedMonthOfOtherYearIsIgnored` |

## Follow-up candidates

_None_ beyond those of `01-planner.md`.
