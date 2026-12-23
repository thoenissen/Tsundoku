Role: reviewer
Commit: c94b00f2bbe03c879ed67eebacca33ac2735754d
Verdict: findings

## Scope

Full review of head `c94b00f2bbe03c879ed67eebacca33ac2735754d` against `origin/main` `6f1e2900341b04ff5515c44b636ba20907b0e08a`. The checkout is this head, and the diff is what `04-implementer.md` describes.

## Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | blocking | `tests/Tsundoku.Client.Tests/Features/Series/SeriesOverviewTests.cs`, `SeriesAreSortedByTitle` | Ineffective test: its summary says the series are sorted "regardless of the case", but `b`, `A`, `c` have the same order in a case-sensitive ordinal sort, because `A` comes before every lower-case letter. With `StringComparer.Ordinal` instead of `StringComparer.CurrentCultureIgnoreCase` in `SeriesOverview.Create`, all 273 client tests still pass. The production code is correct. The plan prescribed these values. | Use titles whose ordinal order differs, for example `B`, `a`, `c`, expected as `a`, `B`, `c`. Tried in a copy: it fails with `StringComparer.Ordinal` and passes with the current code. |
| 2 | note | `tests/Tsundoku.Client.Tests/Features/Series/SeriesFilterTests.cs`, `TextIsFoundInEveryTitle` | `CompareOptions.IgnoreWidth` in `SeriesFilter` has no test: without it all tests pass. The summary of the test does not claim it. | Add a case with full-width letters or half-width kana, for example `ＦＲＩＥＲＥＮ`. |

## Previous findings

_N/A._

## Checks run

- `dotnet tool run reihitsu-format --check`: 0 of 312 files need formatting.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 273 passed, server 230 passed, none failed or skipped.
- Integration tests did not run: Docker is not available. CI runs them.
- Changes to the production code in a copy outside the repository, each followed by the client tests:

| Change | Result |
|---|---|
| `Wishlist` not counted as missing | 2 tests fail |
| Languages not sorted | 1 test fails |
| `IgnoreKanaType` or `IgnoreNonSpace` removed | 1 and 2 tests fail |
| Page does not subscribe to `Store.Changed` | 3 tests fail |
| `SyncService` does not report the failure | 1 test fails |
| `StringComparer.Ordinal` for the titles | all pass (#1) |
| `IgnoreWidth` removed | all pass (#2) |
| Page does not unsubscribe in `Dispose` | all pass; no finding, the code is correct and the plan names no test |
| `SeriesFilter` transient in `Program.cs` | all pass, because the tests have their own registration; the browser run below covers the real one |

- Layout and behavior: the published client in headless Chromium with a stubbed API, `style-src 'self'`, and a script of my own, in `en` and `de` with the same results. The data included a long unbreakable title and a series without a cover.

| Viewport | Filter columns | List columns | Horizontal scrolling |
|---|---|---|---|
| 320, 360 px | 1 | 1 | no |
| 768 px | 2 | 1 | no |
| 900 px | 2 | 2 | no |
| 1280, 1920 px | 4 | 3 | no |

  Text fields, selects and the checkbox row are at least 44 px high. Search by romanized, English and native title, the combination of language and missing volumes, and the no-match text work. The language and missing filters were still set after visiting `/orders`. Searching, filtering and that navigation sent no request to `/api` except for covers. A failed load shows the message, and "Try again" loads the collection. A series links to `/series/{id}`.
- Read without a finding: criteria of #20, plan and listed deviations, all callers of `PullAsync` and `Changed`, `en` and `de` texts, `docs/concept.md` 7.1 and 10, `docs/architecture.md`, scope and hygiene. No endpoint, entity, migration or setting changed.
- The prompt contained no intended solution, suspected cause or hoped-for verdict. No memory entries were used.

## Follow-up candidates

_None_ beyond the one in `02-planner.md`.
