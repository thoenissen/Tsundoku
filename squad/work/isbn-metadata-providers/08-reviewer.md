Role: reviewer
Commit: dceaccde352352415d07dac1b34586f314d7d90e
Verdict: pass

## Scope

Repair delta of #33 against `8265140f4e5afcfa90cfb0843f91c7bf8975bf85`. Head `dceaccde352352415d07dac1b34586f314d7d90e`, base `origin/main` (`e2c8e776224203fecb6c3c5c5f4a559c7cdd442e`). The head matches the prompt and the diff matches `07-implementer.md`; the commits after its `Commit` line only change files in `squad/work/`. The repair did not grow beyond its findings: moving `MarkerPattern` and accepting the comma both belong to finding 4 and are listed in the handover.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 6 | note | `src/Tsundoku.Server/Features/Metadata/VolumeNumberParser.cs`, `NumberExpression` | Caused by the repair: a title that names the same number twice behind a comma or a dash now counts as a list. `ADVANCES IN VIRUS RESEARCH VOL 4, Volume 4` (a real Open Library title) gave 4 before and gives nothing now. `Vol. 1: Volume 1` and `Vol. 1 (Volume 1)` still give 1. Not blocking: the live comparison below found this form in 12 titles, none of them a manga, and the result is a missing proposal, not a wrong one. | If it is changed: do not count a second marked number that equals the first as a list, with such a title in `MarkedNumberIsRead`. |

## Previous findings

- #1, #2, #3: closed in `06-reviewer.md`. The repair does not reopen #1: the `Blue Box` cases still pass. It does not touch the code of #2 and #3.
- #4: closed. `Abby Band 1 und Band 2` and `One Piece Box: Band 1 + Band 2` give no number, and neither do the forms with `bis`, `and`, `&`, `-`, `/` and `, `.
- #5: closed. `docs/architecture.md` names the exception for `Box` and its consequence, and both match the code (`One Piece Box, Vol. 1` gives 1, `One Piece Box, Vol. 1-3` nothing).

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 604 file(s) need formatting.`
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 468 passed, client 1169 passed, 0 failed.
- Docker is not available, so the integration tests did not run. The repair touches no database code.
- The parsers of `8265140` and of the head, compiled side by side outside the repository:
  - The four new test cases give 1 with the old parser and nothing with the new one, so the tests fail without the change.
  - First comparison: 5,257 distinct live texts (titles and the designations in 490/800/830 `$v` and 245 `$n`) from the DNB (18 searches, 11 of them over publishers of manga and comics) and Open Library (11 searches). 33 results differ, none of a manga. Nearly all are real lists such as `Hamburgische Dramaturgie, Band 1 und Band 2`, or designations such as `2022, Band 1`, where the old number was wrong. Two are the form of finding 6.
  - Second comparison: 7,335 distinct titles from 25 further Open Library searches plus the 11 above, aimed at titles with two markers and at English manga publishers. 12 results differ, all in the form of finding 6 (including the two above). None is a manga.
- Confirmed by running: `Band 1 / Band 2` gives 1, as `07-implementer.md` says; the plan prescribes the cut at ` /`.
- No page changed, so the layout check does not apply.

## Follow-up candidates

_None_ beyond those of `01-planner.md`.
