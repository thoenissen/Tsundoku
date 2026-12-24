Role: plan-reviewer
Commit: 8a3822a83552d5a40a3b070fc9b04c6132d49c4c
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|

_None._

## Previous findings
_N/A._

## Maintainer questions
_None._

## Checked
- **Coverage:** compared the six criteria of #88 (no comments) with the plan's table. Each is met; the behavioral ones have named tests, the concept and language criteria are left to the review. The collection overview is out of scope in the issue itself; `/series/new` is excluded with a reason.
- **Premise:** read the header in `SeriesDetailPage.razor`, `CommandProjection.Update(SeriesDto, UpdateSeriesCommand)`, `SyncDtoMapper`, `SyncCommandValidator`, `SeriesForm.razor`, `GetControls`, `app.css`, and the tests to extend. All exist and behave as described: `Series` comes from the client store, the projection replaces both values, 0 is accepted, `.media-summary__text` is a flex column. #83 is closed.
- **Concept:** read sections 6.2 and 10. Both values are optional in 6.2. The sentence to replace exists literally in the row `/series/{id}`, and the change is listed in the plan. No domain rule changes.
- **Conventions:** the page still only reads from the client store; no entity, migration, or setting is involved. Both new keys have an `en` and a `de` text with the same placeholder, and neither key exists yet.
- **Tests:** built the planned tests and resource texts in a scratch copy outside the repository (`dotnet test tests/Tsundoku.Client.Tests -c Release`). Without the page change, `HeaderShowsSeries`, `SeriesIsEdited`, `ChangedDetailsAreShownInHeader`, and two of three cases of `HeaderLeavesOutUnknownValues` fail on the new assertions; the `null`, `null` case passes, as the plan says. With the two planned lines, all 547 client tests pass without a build warning. `reihitsu-format` was not run on the scratch copy. No integration test is needed, because neither server nor database changes.
- **Simplicity:** two conditional lines, reusing the `PublicationStatus.*` texts and the nesting pattern of `Collection.LanguageVolumes`. The existing `SeriesFields.*` labels cannot be reused for both lines: the count's label ends in "(optional)" and neither has a placeholder.
- **Open questions:** the wording follows the maintainer's answer in `00-lead.md` (option A of `01-planner.md`), with the texts unchanged. Showing 0 is no open question: the issue shows known values, and the form and the validator treat only an empty value as missing.

## Follow-up candidates
_None._
