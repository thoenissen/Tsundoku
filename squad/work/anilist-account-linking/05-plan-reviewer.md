Role: plan-reviewer
Commit: 0925930
Verdict: approve

## Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 8 | note | Descriptions in the code that become wrong | One more description becomes wrong: the summary of the `X-CSRF` header names the covers as the only exception. | `src/Tsundoku.Shared/Api/ApiHeaders.cs`, line 11: "every request to `/api` has to carry, except `GET` requests for cover images" | Update it together with `AntiCsrfMiddleware`. |
| 9 | note | Client, linking and messages | The plan does not say whether the confirmation stays open after a failed unlink. If it does, "Cancel" is not among the actions that remove the message, so "The link could not be removed. Please try again." stays on the linked state after the user gave up. | "The message disappears with the next action, that is a tap on 'Link AniList account', 'Link again' or 'Unlink'" | Define the state after a failure in `FailedUnlinkIsReported`, and let "Cancel" remove the message too. |

Both notes can be settled by the implementer without another plan revision.

## Previous findings

- #1 closed. The lock is extracted from `CollectionPage` into `ControlLock` and used by the section. `DoubleTapDoesNotUnlink` fails without it. The text for concept 10 names the lock.
- #2 closed. Both limits use `TimeProvider`, and a limit is told apart from a cancelled request. `ExceededTimeLimitIsReported`, `ExceededTimeLimitKeepsExistingLink`, `SlowAvatarIsLeftOut` and `CallbackWithoutCodeIsReported` cover the missing cases.
- #3 closed. The deletion passes the creation options; tests check the deleting header and that a wrong `state` sets no cookie.
- #4 closed. The section renders again on `CollectionStore.Changed`, with `ExpiryFollowsTimeZoneOfCollection`.
- #5 closed. The message disappears with the next action (`NextActionRemovesOutcome`), and the statement on crafted links is correct now. #9 is a remaining detail for a failed unlink.
- #6 closed. Only `large` is requested.
- #7 closed. All four places are listed. #8 is another place, found in this review.

## Maintainer questions

_None._ The three answers in `00-lead.md` are folded in. The lock applies the existing rule of concept 10.

## Checked

- **Coverage:** read #30 through the REST API (open, no comments). Every criterion and scope item has a solution and a named test. #29 and #16 are closed.
- **Premise, lock:** read `CollectionPage`. The fields and the body of `OnAfterRenderAsync` can move as described, and `GetControls` and `IsLocked` can stay. The four pages derived from it have double-tap tests that guard the extraction.
- **Premise, time limits:** read `AniListClient`, `AniListExtensions`, `AniListRateLimiter`, `CoverImageCache`, `CoverImageDownloader` and `CoverImageService`. A cancellation of the caller passes through both paths, and an abandoned avatar download adds nothing to the context. `Retry-After: 70` is waited for, because it is below the 80 seconds `CanWait` allows at the start of a request.
- **Premise, test helpers:** `FakeAniListServer.HoldResponse`, `FakeCoverServer.HoldResponses`, `TimerRecordingTimeProvider`, `OrderDetailPageTests.WaitForUnlockAsync` and `AniListResilienceTests.ClientTimeoutIsReported` exist and behave as the plan needs. Server tests with a context that never connects exist.
- **Premise, SDK 11.0.101:** ran a small program outside the repository. `Cookies.Delete(name)` writes no `Secure`; `Cookies.Delete(name, options)` writes the attributes with an expiry in the past and without `max-age`. `CancellationTokenSource(limit, TimeProvider)` creates its timer at the given provider.
- **Premise, client:** read `SettingsPage`, `SettingsPageTests`, `SystemSettingsPage`, `CollectionCalendar`, `DashboardPage` and `ClientTestContext`. The statements hold. The other tests of `SettingsPageTests` keep working with the stubbed request.
- **Concept:** compared the plan with 5.3, 6.2, 8.1, 9, 10 and 11, and with *Request pipeline*, *AniList*, *Covers* and *Client data layer* in `docs/architecture.md`. The deviations are listed. The exception in section 11 matches the maintainer's answer.
- **Conventions:** a migration is planned and no new table is created. No `ExecuteUpdate` or `ExecuteDelete`, no new environment variable. The token is encrypted and part of no response. All new keys have `en` and `de` texts.
- **Simplicity:** `ControlLock` is a new class, but it replaces a copy of logic that is easy to get wrong and has two users.
- **Not checked:** the behavior of AniList itself; the plan records it as a risk and asks for one real link around the merge. No build or test of the repository was run. Docker was not used; the integration tests run in CI only.

## Follow-up candidates

_None_ beyond #74, which `00-lead.md` already records.
