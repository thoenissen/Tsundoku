Role: plan-reviewer
Commit: e26d3f2
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 8 | note | Approach 3 (flag of `ClearAsync`), Approach 6 (second tap) | After signing out, the Back button can bring the same running page back from the back/forward cache. The flag that stops every save and the guard against a second tap are then still set: the sign-out button does nothing, and no pull is saved until the page is reloaded. This matters most when the sign-out failed, a case the plan accepts under *Notes*. Today a second attempt works. The restored page also still shows the collection from memory; that part is not new. | Measured in Chromium with the published client of this branch, an open IndexedDB connection and a stubbed sign-out page: after the sign-out and Back, `pageshow` reports `persisted: true` and a variable set before the sign-out still exists. Measured after a successful sign-out, not after a failed one. | Reload the page when it is restored after the sign-out was started (`pageshow` with `persisted`), for example in the function in `app.js` that posts the form. This resets both states and drops the collection from memory. Add Back after the sign-out to step 5 of the Chromium check. |

## Previous findings
- #1: closed. The rule `.icon-button:disabled` after `.icon-button:hover` has the same specificity and therefore wins, including the background. Step 7 measures the appearance in both places.
- #2: closed. The test is named, its commit moves behind the query of the series, and the new signature is covered. Repeated, see *Checked*.
- #3: closed. The plan and the documentation state the real guarantee, and the tests use data that lacks a required property. The planned way to test it works, see *Checked*.
- #4: closed. `ClearAsync` waits for a running save, and `ClearWaitsForRunningSave` covers it.
- #5: closed. The decision is one function, and step 6 covers skipped writes.
- #6: closed. `LocalStore` is added to `DataAccessConventionTests` with the exception for `SignOutForm`.
- #7: closed. Both statements of `docs/architecture.md` are in the list of changes.

## Maintainer questions
_None._

## Checked
- Coverage: both functional criteria, the restore comment on #38 and the general criteria are mapped to named tests and steps of the Chromium check. What is left out belongs to #39 to #42; the scopes of #39, #41 and #42 were read again.
- Premise: read `SyncService`, `SyncClient`, `CollectionStore`, `AccountService`, `ServerAuthenticationStateProvider`, `AuthenticationRedirect`, `MainLayout`, `SettingsPage`, `CultureService`, `ConnectivityService`, `ScanFeedback`, `Program.cs`, the published service worker, `ChangeFeedService` and `SyncEndpoints`. They behave as the plan says. The sign-out exists in exactly two places, and `SyncService` is constructed in exactly the three named places of the server tests.
- `FeedReadsOneSnapshot`: repeated in a scratch copy on PostgreSQL 16 with identity and position as the first query, as a role without superuser rights. Commit after the first query: passes with `RepeatableRead` and with `ReadCommitted`. Commit after the query of the series: passes with `RepeatableRead`, fails with `ReadCommitted`, as it must. The identity differed between databases of one cluster. PostgreSQL 19 is only covered by CI.
- Unreadable data: a test class derived from `JSRuntime` was tried in a scratch copy. A `SyncChangesResponse` survives the round trip; without a required property of a series or of the user, the call throws a `JSException`. In loose mode, bUnit returns a module that is not `null` and no stored data, so existing tests keep their behavior.
- Write rule: `since <= stored cursor <= changes.cursor` with the same database and format leaves no gap with two tabs, skipped writes or a complete response with a lower cursor.
- Order of writes: the flag, the wait for a running save and the check after the own wait leave no write after the clearing within one tab. The remaining window of a second tab is stated in the plan.
- Concept: section 9 compared. The disabled sign-out follows the recorded answer of the maintainer, and all deviations are listed as concept changes.
- Conventions: no migration, environment variable, dependency or new text is needed; `Common.OnlineOnly` exists in both languages.
- Tests: each named test fails without its change. The write rule and the emptying in JavaScript are only covered by the Chromium check; the plan states and explains this.
- Simplicity: no smaller solution found that also detects a restore after the sequence has passed the cursor.
- Open questions: none is missing. Covers in the HTTP cache after the sign-out are recorded in `00-lead.md`.
- The prompt contained no intended solution or hoped-for verdict. The quoted words of the user match the recorded answer of the maintainer.

## Follow-up candidates
_None._
