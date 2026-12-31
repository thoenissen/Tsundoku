Role: plan-reviewer
Commit: 9de672b0cc98099d9dea47247836f2efcb88ab7c
Verdict: revise

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Client, state "Unlinking"; Tests, `AniListLinkSectionTests` | The confirmation has no protection against a double tap. "Unlink" is replaced in place by "Cancel" and "Unlink", so the second tap can land on the confirming button. The confirmation the maintainer asked for is then skipped. The plan names `DeleteOrderConfirmation` as model but not the lock that component gets from its page. The planned test (no request before the confirmation) passes without the lock. | `DeleteOrderConfirmation.razor` disables its button with `IsLocked`. The lock is implemented in `CollectionPage` (`IsLocked`, `OnAfterRenderAsync`, 1 second), which a section of `SettingsPage` cannot derive from, because that class is tied to the collection store and the command dispatcher. Concept 10 requires the lock on every page with such confirmations today. `OrderDetailPageTests.DoubleTapDoesNotDeleteOrder` tests it. | Plan how the section locks the confirming button for a moment after the confirmation appears, add a double-tap test with `FakeTimeProvider`, and mention the lock in the text for concept 10. |
| 2 | blocking | Server, `AniListLinkService`; Tests | The two time limits (60 seconds for code and viewer, 10 seconds for the avatar) have no test, although the plan itself says that the first one surfaces as an `OperationCanceledException` that `AniListClient` does not translate. If this is handled wrongly, the user gets an error response on the callback address instead of `/settings`. The outcome `Failed` for a matching `state` without `code`, or with another `error`, has no test either. | No entry under *Tests* names a limit or these inputs; `LinkWithoutUsableAvatarSucceeds` does not say which cause it covers. `AniListClient.ReportFailuresAsync` passes a cancellation of the caller on. `FakeAniListServer.HoldResponse` and `FakeTimeProvider` exist, so the limits can be tested without real waiting. | Name tests for: AniList not answering within the limit redirects with `Failed` and keeps the existing link; an avatar not arriving in time still links the account; a missing `code` and another `error` redirect with `Failed` without a request to AniList. State that the limits use `TimeProvider`. |
| 3 | note | Server, callback step 3; Tests | Deleting the cookie of the pending link is untested. A browser ignores a deletion of a `__Host-` cookie that lacks `Secure` and `Path=/`, so `Cookies.Delete(name)` without options would leave it in place. | The plan sets the attributes only for creating the cookie. | Say that the deletion uses the same attributes and assert the `Set-Cookie` header; also assert that a wrong `state` does not delete the cookie. |
| 4 | note | Client, expiry date | Returning from AniList always starts the app anew. The section can therefore render before the first pull has delivered the time zone, and `CollectionCalendar` then uses the one of the browser. The date can be off by one day and stays so unless the section renders again. | `CollectionCalendar.GetTimeZone` falls back to the local time zone; `CollectionStore.TimeZone` is only set by a pull; `DashboardPage` and other pages subscribe to `Store.Changed` for this. | Let the section render again on `CollectionStore.Changed`, with a test. |
| 5 | note | Client, "Outcome" | (a) The outcome is kept in a field, and the plan does not say when it disappears. "AniList was not linked because access was denied" would stay visible after a later unlink. (b) "A crafted link cannot claim success" only holds for users without a link. | Plan text; `Linked` is shown whenever the loaded data contains an account. | Clear the outcome on the next action and correct the statement. The remaining case is harmless. |
| 6 | note | Server, `GetViewerAsync` | The query requests `large` and `medium`, but the plan does not say when `medium` is used. | `AniListAccount` holds a single avatar address. | Request only the size that is used, or state the fallback. |
| 7 | note | Data; Concept and documentation | More descriptions become wrong than the plan lists. | "Both queries are limited to the formats" in the remarks of `AniListQueries`; "Cover images of series and volumes" in `TsundokuDbContext.CoverImages`; "series or volume" in the remarks of `CoverImageService.AddFromUrlAsync`; the section *Covers* in `docs/architecture.md`. | Add them to the files to update. |

## Previous findings

_N/A._ This is the first plan review of the run.

## Maintainer questions

_None._ The three answers in `00-lead.md` are folded into the plan. Finding 1 applies the existing rule of concept 10 and needs no new decision.

## Checked

- **Coverage:** #30 read through the REST API (no comments). Every acceptance criterion and scope item has a planned solution and a named test. The tests for two users and for encryption are integration tests and only run in CI.
- **Dependencies:** #29 and #16 are closed.
- **Premise, server:** read `ApiPaths`, `AntiCsrfMiddleware`, `ApiExtensions`, the authentication registration, `HttpContextAuditUserProvider`, `AniListClient`, `AniListExtensions`, `AniListRateLimiter`, `CoverImageService`, `CoverImageDownloader`, `CoverImageCache`, `SystemSettingsEditor` and `AccountApiEndpoints`. The plan's statements hold. The callback is rejected with `400` today. An avatar download that is given up adds nothing to the context.
- **Premise, client:** read `SettingsPage`, `SystemSettingsPage`, `SystemSettingsClient`, `CollectionCalendar`, `CollectionPage`, `ClientTestContext`, `SettingsPageTests` and the published service worker. The statements hold, including the single-request assertion in `ChangingLanguageStoresItAndReloads` and `/api/` being left to the server.
- **Callback security:** `state` is bound to the browser by an encrypted `__Host-` cookie, the user comes from the cookie, the redirect is local, and AniList is only contacted after the check. This matches the exception the maintainer approved.
- **Concept:** compared with 5.1, 5.3, 6.1, 6.2, 8.1, 9, 10 and 11. The deviations are listed in the plan; only the lock of finding 1 is missing.
- **Conventions:** no owned type, no cascade, no `ExecuteUpdate` or `ExecuteDelete`, no new environment variable. `app_users` has its trigger (`AddChangeSequenceTrigger`). The token is encrypted and part of no response. All listed keys have `en` and `de` texts.
- **Simplicity:** storing the avatar as `CoverImage` reuses existing code; no smaller approach found that respects the Content Security Policy.
- **Not checked:** the behavior of AniList itself. The plan names this as an open risk and asks for one real link around the merge. No build or test was run; Docker is not available.

## Follow-up candidates

_None_ beyond #74, which `00-lead.md` already records.
