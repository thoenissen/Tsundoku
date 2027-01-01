Role: reviewer
Commit: 8265140f4e5afcfa90cfb0843f91c7bf8975bf85
Verdict: pass

## Scope

Repair delta of #33 against `f311b038d447d9ba3664039c9a81f86cb44e5199`. Head `8265140f4e5afcfa90cfb0843f91c7bf8975bf85`, base `origin/main` (`e2c8e776224203fecb6c3c5c5f4a559c7cdd442e`). The head matches the prompt and the diff matches `05-implementer.md`; the commits after its `Commit` line only change files in `squad/work/`. The repair did not grow beyond its findings: joining title and subtitle for the check of sets belongs to finding 1 and is listed in the handover.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 4 | note | `src/Tsundoku.Server/Features/Metadata/VolumeNumberParser.cs`, `NumberExpression` | A list or range that repeats the marker is not recognized: `Abby Band 1 und Band 2` (a real DNB title) gives series `Abby` and number 1, although concept 8.2 says that an ISBN of several volumes has no number. The code was already part of the first review, which missed this; it is not caused by the repair, which only makes it reachable behind `Box` as well (`One Piece Box: Band 1 + Band 2` gives 1). Not blocking, because I found it in no manga title: 96 DNB searches over 16 publishers of manga, comics and light novels gave 158 titles with an ISBN that reach the title parser, none of this form. The user also confirms the proposal. | Allow an optional marker between the connecting word or sign and the second number, and add the title to `NoVolumeIsInvented`. |
| 5 | note | `docs/architecture.md`, line 101 | "rather returns nothing than the number of a set" no longer holds without exception: by the decision in `00-lead.md`, `One Piece Box, Vol. 1` is read as volume 1 of `One Piece Box`. | Add that `Box` directly in front of a marked number counts as part of the series name. |

## Previous findings

- #1: closed. `Blue Box, Vol. 1` gives `Blue Box` and 1, also with the number in the subtitle. Open Library still returns this title for 9781974734627. Sets named in the finding stay without a number.
- #2: closed. `OlderPublicationFieldIsUsed` is the only test of the feature that fails with `GetFields("999")`.
- #3: closed. `OtherPublicationStatementIsIgnored` and `AnnouncedMonthOfOtherYearIsIgnored` are each the only failing test without their condition.

## Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 604 file(s) need formatting.`
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 464 passed, client 1169 passed, 0 failed.
- Docker is not available, so the integration tests did not run, and I did not run them in another way. The repair touches no database code.
- Five mutations in a copy outside the repository, run against the 114 unit tests of the feature: the three of findings 2 and 3; `SetExpression` without the lookahead (3 failures, exactly the new `Blue Box` cases); `SetExpression` without `box` (6 failures).
- The parser, compiled from the repository sources, against 424 live titles, mostly with `Box`, from the DNB (12 searches) and Open Library (3 of 4 searches gave no usable answer). All 13 titles with `Box` that got a number have a single marked number, and `Box` is part of their name (for example `Talk-Box Vol. 15`); none is a manga box. Real boxes such as `Lustiges Taschenbuch Ultimate Phantomias Box Band 43 - 48` get none.
- No page changed, so the layout check does not apply.

## Follow-up candidates

_None_ beyond those of `01-planner.md`.
