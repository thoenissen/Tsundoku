Role: plan-reviewer
Commit: ac7bba02eb9c596ac988056e4981721ccd001bf0
Verdict: approve

Reviewed plan: `02-planner.md`. #20 is the only issue of the run and has no comments.

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Acceptance criteria, `app.css`, Layout check | "Several [columns] from 48rem on" does not hold for the list. Just above the breakpoint the side navigation leaves room for one column only, while the filter controls already share a row there. The layout check at 360 px and 1280 px does not see this range. | `app.css`: `--side-nav-width: 15rem` and `.app-content` padding `2rem` on both sides leave 768 - 240 - 64 = 464 px at 48rem. Two columns of `minmax(16rem, 1fr)` need 512 px plus the gap, so a viewport of about 830 px. | Also check 768 px width: no horizontal scrolling, and the four controls stay readable or wrap in the 464 px. One list column there is acceptable; correct the wording. |
| 2 | note | Tests, `FailedLoadKeepsLayout` | The existing test only waits for the request to be recorded. The stub records it before it throws, so an assertion on `HasLoadFailed` directly afterwards is not ordered after the failure reaches the store. | `MainLayoutTests.FailedLoadKeepsLayout`, `StubHttpMessageHandler.SendAsync` | Put the `HasLoadFailed` assertion inside `WaitForAssertion`. |
| 3 | note | `CollectionStore`, `SyncService`, `Collection.LoadFailed` | The issue does not ask for the failed-load state. The plan gives a reason for it but does not name it as an addition to the scope. It is justified: without it the page would show the loading indicator forever, and no smaller change lets the page know. | `MainLayout.OnInitializedAsync` ignores the result of `PullAsync`; `DataAccessConventionTests` forbids pages to inject `SyncService` | The lead records it under `Decisions`. No plan change needed. |

## Previous findings

_N/A._

## Maintainer questions

_None._

## Checked

- **Coverage:** compared every scope item and criterion of #20 with the two tables of the plan. All are covered; "has open orders" is deferred by the issue text itself, and #24 is open. The layout criterion has no automated test, which the plan states together with a browser check as replacement.
- **Dependencies:** #18 and #19 are closed (`gh api`).
- **Premise, store and sync:** read `CollectionStore`, `SyncService`, `SyncClient`, `CommandDispatcher`. The parameterized queries scan the whole dictionary, `GetChangesAsync` returns `null` for every kind of failure, and the first pull is started only by `MainLayout`.
- **Premise, failed sign-in request:** when `api/account/me` fails, no pull is started, but `App.razor` then shows `AuthenticationRedirect` with its own notice and retry instead of the page. So `HasLoadFailed` covers the remaining case. The retry through `Navigation.Refresh(true)` is the existing pattern (`AuthenticationRedirect`, `UpdateNotice`).
- **Premise, reused parts:** the named CSS classes, resource keys, DTO properties, `SyncTestData` and existing tests exist as described. `TitleRomaji` holds the main title because of `AddSeriesCommands.GetMainTitle`.
- **Premise, text comparison in WebAssembly** (left unchecked by the plan): published a throwaway Blazor WebAssembly app with `BlazorWebAssemblyLoadAllGlobalizationData` outside the repository and ran it in headless Chromium. With the four planned options, `shojo`, `POKEMON` and `ふりーれん` find `Shōjo Kageki`, `Pokémon` and `葬送のフリーレン`; `journey’s` with a typographic apostrophe finds `Journey's`; `naruto` does not find `Frieren`. No exception was thrown.
- **Concept:** sections 7.1, 8.4, 9 and 10. The definition of "missing" agrees with the Check mode; the changes to 7.1 and 10 are listed. Reading only from the store matches section 9.
- **Conventions:** feature folder, code-behind, no nested types, texts in both languages, no inline style, no `Virtualize`, no new setting or dependency, no model change and therefore no migration.
- **Tests:** each new test fails without the change and asserts its criterion. `SearchAndFiltersSendNoRequests` checks the visible titles besides the empty request list, so it does not pass on a page without function. No behavior needs the database.
- **Simplicity:** no existing helper aggregates the collection. `AniListMediaSummary` takes an `AniListMediaResponse` and does not fit; reusing its CSS classes is right.
- **Maintainer answers:** all four answers in `00-lead.md` are reflected in the approach, the tests and the concept changes.
- The prompt contained no intended solution, suspected cause or hoped-for verdict. No memory entries were used. No build or test of the repository was run, because nothing has changed yet.

## Follow-up candidates

_None_ beyond the one in `02-planner.md`. Confirmed: none of #24, #25, #26 and #27 mentions the "has open orders" filter.
