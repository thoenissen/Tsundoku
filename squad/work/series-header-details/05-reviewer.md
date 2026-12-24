Role: reviewer
Commit: 1efff00d239c0a3dd25fc2e67b1856a2c9ccc67d
Verdict: pass

## Scope
Head `1efff00d239c0a3dd25fc2e67b1856a2c9ccc67d`, base `origin/main` at `b90f2acaf2da098e687b523b6e5f7df40a352380` (also the merge base). Full review. The checkout is the named head, and the diff is what `04-implementer.md` describes; the head commit adds only that handover to `8fbb9da`.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

## Previous findings
_N/A._

## Checked
- **Criteria of #88 (no comments):**
  - Known values are shown and unknown ones left out: two conditional lines in `SeriesDetailPage.razor`, proved by `HeaderShowsSeries` and `HeaderLeavesOutUnknownValues`.
  - A change in the form is visible in the header: `CommandProjection.Update` replaces both values, proved by `ChangedDetailsAreShownInHeader` (changed) and `SeriesIsEdited` (cleared).
  - The concept describes the header: section 10, row `/series/{id}`.
  - Both new keys exist in `en` and `de` with the same placeholder, and everything else is in English.
- **Plan and maintainer's answer:** implemented as planned, without a deviation. Both values carry a label.
- **Tests:** with the `origin/main` version of `SeriesDetailPage.razor` in a scratch copy, 5 of the 101 cases of `SeriesDetailPageTests` fail: `HeaderShowsSeries`, `SeriesIsEdited`, `ChangedDetailsAreShownInHeader`, and the `0, null` and `null, Finished` cases. The `null, null` case passes there, as the plan says. No test was weakened, skipped, or deleted.
- **Scope and hygiene:** nothing outside the run's scope, no `TODO`, issue number, or debug code. No endpoint, entity, migration, or setting is touched.

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 356 file(s) need formatting.`
- `dotnet build -c Release`: `Build succeeded.`, 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`, directly after that build: `Tsundoku.Client.Tests` 547 passed, `Tsundoku.Server.Tests` 235 passed, 0 failed, 0 skipped
- Not run: the integration tests, because `docker info` finds no daemon.
- Not checked: the header in a browser.

## Follow-up candidates
_None._
