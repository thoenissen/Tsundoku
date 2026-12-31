Role: planner
Commit: 954430f20f7d0d4fbd48d4fe1c22df8ca23ff8f7
Verdict: plan ready

## Goal

Every user can link their own AniList account on `/settings`. The app sends the browser to AniList, and after the approval the user is back on `/settings` and sees the name and avatar of the linked account and the date the link expires. The user can link again (also with another account) and unlink after a confirmation. Two users may also link the same AniList account. The access token is stored encrypted and never reaches the browser or the log. Reading the progress with this token is #31.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Two users can link two different AniList accounts | Link stored per `AppUser`; the callback takes the user from the pending link that user started | `AniListLinkApiTests.TwoUsersLinkDifferentAccounts` (integration) |
| Tokens are stored encrypted | `AniListLinkService` protects the token with Data Protection before it sets `AppUser.AniListTokenEncrypted` | `AniListLinkApiTests.TokenIsStoredEncryptedAndNeverExposed` (integration) |
| Invalid `state` is rejected | `AniListLinkStateProtector` compares `state` with the pending link in a cookie; on a mismatch AniList is not contacted and nothing is stored | `AniListLinkStateProtectorTests`, `AniListLinkEndpointsTests.InvalidStateIsRejected` (unit), `AniListLinkApiTests.StateOfOtherUserIsRejected` (integration) |
| English code, comments and documentation | Implementation | Review |
| Formatter, warning-free build, tests | Implementation | CI |
| All new UI texts in `en` and `de` | Keys under *Localization and configuration* | `SharedResourcesTests` (exists) |

Scope items without a criterion of their own:

| Scope item | Met by | Test |
|---|---|---|
| Link button → authorization with `state` | `POST /api/anilist/link`, `AniListLinkSection` | `AniListLinkEndpointsTests.StartReturnsAuthorizationUrl`, `AniListLinkSectionTests.LinkOpensAniList` |
| Callback: exchange code, fetch viewer (ID, name, avatar) | `AniListOAuthClient`, `AniListClient.GetViewerAsync` | `AniListOAuthClientTests`, `AniListClientTests`, `AniListLinkApiTests` |
| Expiry date | `AppUser.AniListTokenExpiresAt` | `AniListLinkApiTests.LinkStoresAccountAndExpiry` |
| Show linked account and expiry; unlink | `GET` and `DELETE /api/anilist/link`, `AniListLinkSection` | `AniListLinkSectionTests`, `AniListLinkApiTests.UnlinkRemovesAccount` |

## Approach

### How the returning request is authenticated

The return from AniList is a cross-site top-level `GET`. The browser sends neither `X-CSRF` nor the `SameSite=Strict` authentication cookie. The path stays `/api/anilist/callback`.

1. `POST /api/anilist/link` (signed in, `X-CSRF`) creates a random `state` of 32 bytes and a pending link (`state`, user ID, redirect URL, expiry in 15 minutes). The pending link goes, protected with Data Protection, into a cookie `__Host-Tsundoku-AniList`: `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, `MaxAge` 15 minutes. The response holds the authorization URL.
2. The browser sends a `Lax` cookie on the return. The callback accepts the request only if the cookie can be decrypted, is not expired and holds the same `state` (`CryptographicOperations.FixedTimeEquals`). The user comes from the cookie, never from the URL.
3. The callback always answers with a local redirect to `/settings?aniList=<outcome>`. The app then loads its data with same-origin requests, which carry the `Strict` cookie, as after the sign-in at `/signin-oidc`.

Reasons and alternatives:

- `state` alone is not enough: without the binding to the browser, an attacker could let a victim finish the attacker's link. The cookie provides it.
- Setting the authentication cookie to `Lax` is rejected; it weakens every other endpoint.
- Passing `code` through the client is rejected; it puts the code into the history and does not avoid the exemptions below.
- The expiry is part of the payload and checked with `TimeProvider`, because `ITimeLimitedDataProtector` uses the system clock and cannot be tested with a fake one.

### Server, `Infrastructure/Api`

- `ApiPaths.IsAniListCallbackRequest(HttpRequest)`: `GET` and exactly `AniListCallback`. `AntiCsrfMiddleware` exempts it next to the covers.
- `ApiExtensions` calls `MapAniListLinkEndpoints`.

### Server, `Features/AniList`

- `AniListLinkEndpoints`
  - `GET /anilist/link` → `AniListLinkResponse`; `401` if the user no longer exists, as in `AccountApiEndpoints`.
  - `POST /anilist/link` → `200` with `AniListLinkStartResponse`, or `409` if the client ID or secret is missing.
  - `DELETE /anilist/link` → `204`, also if nothing is linked.
  - `GET /anilist/callback` (`AllowAnonymous`; `code`, `state`, `error` optional) → redirect with the outcome, `Cache-Control: no-store`.
- Order in the callback:
  1. `error=access_denied` → `Denied`, whatever the `state`; nothing is changed and the cookie stays.
  2. No matching pending link → `InvalidState`. The cookie stays, so an old tab does not destroy a newer attempt.
  3. Matching pending link: delete the cookie. No `code` or another `error` → `Failed`, without a request to AniList.
  4. Set `HttpContext.User` to a principal with the claim `TsundokuClaimTypes.UserId` of the pending link, so that `HttpContextAuditUserProvider` records the user in `UpdatedBy` (concept 6.1) instead of the system.
  5. `AniListLinkService.CompleteAsync` → `Linked` or `Failed`.
- Cookie attributes come from one place, used for creating and deleting. `Cookies.Delete(name)` alone omits `Secure`, and browsers ignore a `Set-Cookie` for a `__Host-` name without it, so the deletion passes the same options.
- `AniListLinkStateProtector` (singleton): creates and reads the pending link (`AniListPendingLink`); purpose `Tsundoku.AniListLinkState`.
- `AniListLinkService` (scoped)
  - `GetAsync`, `CompleteAsync`, `UnlinkAsync`; public constant `TokenProtectorPurpose = "Tsundoku.AniListToken"`, following `SystemSettingsService`.
  - `CompleteAsync`: redeem the code, load the viewer, download the avatar, then load the user and save everything with one `SaveChangesAsync`. Nothing touches the database before the requests are finished, and no transaction is open during them.
  - Time limits: code and viewer together get 60 seconds, waiting for the avatar 10 seconds. A rate limit could otherwise keep the user on a blank page for longer than the proxy timeout of 100 seconds in `docs/operations.md`. Both limits are a `CancellationTokenSource(limit, TimeProvider)` linked with the token of the request, so tests control them with a fake clock.
  - A limit that is over arrives as `OperationCanceledException`, because `AniListClient.ReportFailuresAsync` and `CoverImageCache` pass on a cancellation of the caller. It is handled as a limit only if the token of the request itself is not cancelled; a cancelled request of the browser is not caught. Nobody else logs an exceeded limit, so the service logs a warning.
  - `Failed`: `AniListException`, the 60 seconds are over, missing client settings, a missing user, `DbUpdateConcurrencyException`. An existing link stays as it is.
  - No usable avatar (`CoverImageException`, the 10 seconds are over, no `https` address below `https://s4.anilist.co/`) → the account is linked without one.
  - Linking again replaces all fields and soft-deletes the old avatar. Unlinking clears all AniList fields and soft-deletes the avatar. Never `ExecuteUpdate` or `ExecuteDelete`.
- `AniListOAuthClient` (typed client, base address `https://anilist.co`)
  - `CreateAuthorizationUrl(clientId, redirectUrl, state)` → `/api/v2/oauth/authorize` with `response_type=code`.
  - `RedeemCodeAsync(code, redirectUrl, cancellationToken)` → `POST /api/v2/oauth/token` as JSON (`grant_type=authorization_code`, client ID, client secret, redirect URL, code) → access token and lifetime.
  - No retry, because a code can be used once. No rate limit handler, because `AniListRateLimiter` belongs to the GraphQL host. `HttpClient.Timeout` of 30 seconds (system clock, like the existing `ClientTimeout`), no redirects, limited response size.
  - A failure, including its own timeout, becomes an `AniListException` with the status code only; bodies are never logged. A cancellation of the caller passes through, as in `AniListClient`.
  - Lifetime: `expires_in` if it is positive, otherwise 365 days. The documentation of AniList guarantees one year but does not mention the field.
- `AniListClient.GetViewerAsync(accessToken, cancellationToken)` with `AniListQueries.Viewer` (`Viewer { id name avatar { large } }`) → `AniListAccount` (ID, name, optional avatar address). Only `large` is requested: it stays sharp on high-resolution screens, and there is no fallback to another size. `SendAsync` gets an optional access token for the `Authorization: Bearer` header. Uses the existing pipeline: the query is read-only, so its retries are safe.
- `AniListRedirectUrl.Create(GeneralOptions, HttpRequest)`: extracted from `SystemSettingsEditor.GetSettings`, which uses it from now on. The URL shown for registration and the one sent to AniList are then always identical, which AniList requires.
- New types in `Protocol`: token request, token response, viewer data, viewer, avatar.
- `AddTsundokuAniList` registers the new services.

### Server, avatar

The avatar is stored as a `CoverImage` through `CoverImageService.AddFromUrlAsync` and shown with `GET /api/covers/{id}`. The browser must not load it from AniList (`img-src 'self'`, concept 8.1). This reuses validation, download limits, serving and the existing CSRF exemption for images, and #32 can show the same avatars. A proxy endpoint like the one for search covers would need another exemption and would depend on AniList for every display. The avatar is a snapshot from the time of linking.

### Descriptions in the code that become wrong

| Place | Change |
|---|---|
| `AntiCsrfMiddleware` (summary, remarks), `ApiExtensions.UseTsundokuAntiCsrf` (summary) | Name the callback as second exemption and what protects it |
| `AniListQueries` (remarks: "Both queries are limited to the formats") | Only the queries for media are |
| `AniListClient` (remarks: "logged without the search text") | Also without the access token |
| `CoverImage` (summary), `TsundokuDbContext.CoverImages` (summary) | Also avatars of users |
| `CoverImageService.AddFromUrlAsync` (returns, remarks: "series or volume") | Any entity using the image |

### Shared, `Features/AniList`

- `AniListLinkResponse`: `IsConfigured`, `Account` (`AniListLinkedAccountResponse?`: `UserName`, `AvatarImageId?`, `ExpiresAt`)
- `AniListLinkStartResponse`: `AuthorizationUrl`
- `AniListLinkOutcome`: `Linked`, `Denied`, `InvalidState`, `Failed`, plus a constant for the query parameter `aniList`

The token and its existence as a value are part of no response.

### Client, components

- `Features/AniList/AniListLinkClient`: `GetAsync`, `StartAsync`, `UnlinkAsync`; reports failures as a result like `SystemSettingsClient` and handles the same exceptions. Registered in `Program.cs` and `ClientTestContext`. The section may use it directly: linking is online-only and not part of the collection, like the system settings.
- `Features/Settings/AniListLinkSection` (`.razor` and `.razor.cs`): a card on `SettingsPage` between account and about. `SettingsPage` stays small.

| State | Shown |
|---|---|
| Loading / loading failed | `LoadingIndicator` / message with "Try again" |
| API client missing, nothing linked | Hint with a link to `/settings/system`, no link button |
| Not linked | Introduction, button "Link AniList account" |
| Linked | Avatar, name, "Valid until", buttons "Link again" and "Unlink" |
| Expired | As linked, with a notice instead of "Valid until" |
| API client missing, account linked | As linked, with the hint instead of "Link again" |
| Unlinking | Inline confirmation in the style of `DeleteOrderConfirmation`: the question with the account name, "Cancel" and "Unlink" (`button--danger`). Nothing is sent before the confirmation; "Cancel" returns to the linked state |
| Offline | `Common.OnlineOnly`, controls disabled with a `fieldset`; loads when the connection returns, like `SystemSettingsPage` |

- "Link again" is always available when an API client exists, because a token cannot be refreshed and #47 needs this action.
- `app.css`: a small block for the round avatar next to the text. No inline styles. Long names wrap (`overflow-wrap: anywhere`).

### Client, protection against a double tap

Controls are replaced in place here as on the pages of the collection: "Unlink" by the confirmation, "Cancel" by "Link again", and after unlinking the confirmation by "Link AniList account". The second tap of a double tap must neither unlink nor open AniList. The section therefore follows the existing rule of concept 10: buttons that send a request ("Link AniList account", "Link again", the confirming "Unlink") are locked for 1 second after the controls were replaced.

- The lock is extracted from `CollectionPage` into a class `Infrastructure/Controls/ControlLock`, which `CollectionPage` and `AniListLinkSection` use. The section cannot derive from `CollectionPage` (collection store, dispatcher, visits). Copying the logic is rejected: that the lock starts only after the rendering, and that a newer lock replaces a running one, are the details that are easy to get wrong.

  ```csharp
  bool IsLocked(object controls);                             // running, or the controls differ from the rendered ones
  Task<bool> StartAsync(object controls, TimeProvider clock); // from OnAfterRenderAsync; true: the lock has ended, render again
  void Dispose();                                             // ends a running lock
  ```

- `CollectionPage` keeps `GetControls`, `IsLocked` and its behavior; only the fields and the body of `OnAfterRenderAsync` move.
- The section's controls state: load state, API client present, account present, confirmation open, shown message, and the number of started links.
- Every handler that sends a request checks the lock and the busy state itself, because a tap can arrive before the button is rendered as disabled.
- "Cancel", "Try again" and the "Unlink" that opens the confirmation are not locked, as on the other pages.

### Client, linking and messages

- "Link" calls `StartAsync` and then `NavigateTo(url, forceLoad: true)`. Afterwards the section is no longer busy: a page the browser restores with the back button would otherwise stay disabled. The browser keeps the page alive until AniList answers, so a second tap could start another link whose cookie no longer matches the page being opened. The number of started links in the controls state locks the buttons for a moment and prevents this.
- The section shows at most one message: the outcome of the return, a failed start, or a failed unlink.
- Outcome of the return: read from the query once, kept in a field, then the query is removed with `NavigateTo("settings", replace: true)` so that a reload does not repeat it. Unknown values are ignored.
- The message disappears with the next action, that is a tap on "Link AniList account", "Link again" or "Unlink". Loading, "Try again" after a failed load and a lost connection keep it.
- `Linked` is only shown if the loaded data contains an account. A crafted link can therefore not claim success to a user without a link. To a user with a link it can show "Your AniList account is linked.", which is true, and any user can be shown one of the failure messages. Both are harmless, because the parameter changes nothing.

### Client, expiry date

- The date uses the configured time zone. `CollectionCalendar` gets `GetDate(DateTimeOffset)`, and `Today` uses it.
- Returning from AniList starts the app anew, so the section can render before the first pull has delivered the time zone. The section subscribes to `CollectionStore.Changed`, renders again and unsubscribes in `Dispose`, like `DashboardPage`.
- Whether the link is expired is decided by comparing `ExpiresAt` with `TimeProvider`, not by the date.

### Layout check

Required by the maintainer: Chromium with a stubbed API, phone and desktop width, `de` and `en`. States to check: not linked, API client missing, linked with avatar and a long name, linked without avatar, expired, confirmation, one outcome of success and one of failure, offline. Buttons are disabled for the first second after a change; check both this and the enabled state once. `SettingsPage` is the only changed page; `/settings/system` changes only on the server.

## Data and migrations

- `AppUser`, all optional: `AniListUserId` (`int`), `AniListUserName` (max. 100), `AniListAvatarImageId` (foreign key to `CoverImage`), `AniListTokenEncrypted` (text), `AniListTokenExpiresAt`. The user counts as linked if `AniListTokenEncrypted` is set.
- Migration `AddAniListAccount`. No new table: `app_users` already has its change-sequence trigger.
- No unique index on `AniListUserId`: two users may link the same AniList account.
- The change feed does not contain users (concept 9), so nothing changes there.

## Localization and configuration

No new settings and no environment variables. New keys in `SharedResources.resx` and `SharedResources.de.resx`:

| Key | en | de |
|---|---|---|
| `AniListLink.Title` | AniList | AniList |
| `AniListLink.Intro` | Link your AniList account so that Tsundoku can read your reading progress. | Verknüpfe dein AniList-Konto, damit Tsundoku deinen Lesefortschritt lesen kann. |
| `AniListLink.NotConfigured` | Linking needs an AniList API client. Enter it in the system settings first. | Zum Verknüpfen wird ein API-Client von AniList benötigt. Trage ihn zuerst in den Systemeinstellungen ein. |
| `AniListLink.Link` | Link AniList account | AniList-Konto verknüpfen |
| `AniListLink.LinkAgain` | Link again | Erneut verknüpfen |
| `AniListLink.Unlink` | Unlink | Verknüpfung aufheben |
| `AniListLink.UnlinkQuestion` | Unlink the AniList account "{0}"? You can link it again at any time. | Verknüpfung mit dem AniList-Konto „{0}“ aufheben? Du kannst es jederzeit erneut verknüpfen. |
| `AniListLink.ValidUntil` | Valid until {0} | Gültig bis {0} |
| `AniListLink.Expired` | The link expired on {0}. Link your account again. | Die Verknüpfung ist am {0} abgelaufen. Verknüpfe dein Konto erneut. |
| `AniListLink.Outcome.Linked` | Your AniList account is linked. | Dein AniList-Konto ist verknüpft. |
| `AniListLink.Outcome.Denied` | AniList was not linked because access was denied. | AniList wurde nicht verknüpft, weil der Zugriff abgelehnt wurde. |
| `AniListLink.Outcome.InvalidState` | The request to link AniList is invalid or has expired. Please start again. | Die Anfrage zum Verknüpfen von AniList ist ungültig oder abgelaufen. Bitte starte erneut. |
| `AniListLink.Outcome.Failed` | AniList could not be linked. Please try again. | AniList konnte nicht verknüpft werden. Bitte versuche es erneut. |
| `AniListLink.LoadFailed` | The AniList link could not be loaded. Please try again. | Die Verknüpfung mit AniList konnte nicht geladen werden. Bitte versuche es erneut. |
| `AniListLink.UnlinkFailed` | The link could not be removed. Please try again. | Die Verknüpfung konnte nicht aufgehoben werden. Bitte versuche es erneut. |

A failed start uses `Outcome.Failed`. Existing keys are used for cancel, try again, offline and the name of the system settings.

## Concept and documentation

- `docs/concept.md`
  - 6.2: the new fields of `AppUser`; `CoverImage` also holds avatars; two users may link the same AniList account.
  - 8.1: flow, pending link in the cookie with its 15 minutes, outcomes, avatar as a snapshot, linking again, unlinking after a confirmation (removes the token from Tsundoku only).
  - 10: content of the AniList section on `/settings`, including the confirmation, and that its buttons that send a request are locked for a moment as on the page of a series.
  - 11 (approved by the maintainer): `GET /api/anilist/callback` is the second exception from the `X-CSRF` header and, besides the setup API, from the required sign-in, with the reason and what protects it: the random `state` matched against the encrypted `SameSite=Lax` cookie, valid for 15 minutes. The authentication cookie stays `Strict`. The sentences "only the setup API does" and "the only exception" are corrected.
- `docs/architecture.md`
  - *Request pipeline*: steps 3 and 6 (the callback needs neither header nor sign-in).
  - *AniList*: a part on account linking, with the second client and the two time limits. The sentence that the folder contains "the typed client of the AniList GraphQL API" is corrected, because `AniListOAuthClient` does not pass the listed handlers.
  - *Covers*: the first sentence and the description of `AddFromUrlAsync` also name avatars.
  - *Client data layer*: `ControlLock` in one sentence.
- `docs/anilist.md`: how a user links, links again and unlinks; that access can be revoked at AniList as well; that existing links stay when the API client changes.

## Tests

Test-first, in this order. Tests marked (I) need the database and run in CI only.

`Tsundoku.Server.Tests`:

- `Infrastructure/Api/ApiPathsTests`: the callback is recognized for `GET` only and only for the exact path.
- `Features/AniList/AniListLinkStateProtectorTests`: the created `state` is accepted and returns user and redirect URL; rejected are another, an empty and a missing `state`, a missing or modified cookie value, and a pending link older than 15 minutes (`FakeTimeProvider`); two calls create different states.
- `Features/AniList/AniListOAuthClientTests`: parameters and encoding of the authorization URL; body of the token request; lifetime from `expires_in` and the fallback; error status, invalid JSON, a missing token and its own timeout (shortened as in `AniListResilienceTests.ClientTimeoutIsReported`) become `AniListException`; a cancellation of the caller passes through; exactly one request is sent after a `500`; neither code, secret nor response body appears in the log.
- `Features/AniList/AniListClientTests`: the viewer is mapped, also without an avatar; the request carries the token, the requests for search and media carry none; `401` becomes `AniListException`.
- `Features/AniList/AniListLinkEndpointsTests` (test server with a context that never connects, as in `CoverImageServiceTests`; `AntiCsrfMiddleware` included; clock `TimerRecordingTimeProvider`):
  - `StartReturnsAuthorizationUrl`: `state`, redirect URL and the attributes of the cookie
  - `StartWithoutApiClientIsRejected`: `409`
  - `InvalidStateIsRejected`: missing, wrong and expired; redirect with `InvalidState`, no request to AniList, no `Set-Cookie`, so the pending link stays
  - `DeniedAccessIsReported`: redirect with `Denied`, no request to AniList, no `Set-Cookie`
  - `CallbackWithoutCodeIsReported`: matching `state`, once without `code` and once with another `error`; redirect with `Failed`, no request to AniList. `Set-Cookie` deletes the cookie: expiry in the past, `Path=/`, `Secure`, `HttpOnly`, `SameSite=Lax`
  - `ExceededTimeLimitIsReported`: redirect with `Failed` after 60 seconds on the fake clock, in two cases: the token request is held back (`FakeAniListServer.HoldResponse`), and the viewer request is answered with `429` and `Retry-After: 70`, which the pipeline waits for because it fits into its 90 seconds. The timer of the limit is recorded as well, so the test waits for the delay of 70 seconds before it advances the clock
- `Features/AniList/AniListLinkServiceTests` (I) (service with a real context, fake clock, no sign-in):
  - `ExceededTimeLimitKeepsExistingLink`: all fields and the avatar of the existing link are unchanged
  - `SlowAvatarIsLeftOut`: `FakeCoverServer.HoldResponses`, 10 seconds on the fake clock; the account is linked without an avatar
- `Features/AniList/AniListLinkApiTests` (I): `FakeAniListServer` gets a method to serve `AniListOAuthClient`; one instance for OAuth, one for GraphQL. The return is sent **without** the authentication cookie and `X-CSRF`, only with the cookie of the pending link, because the test client does not enforce `SameSite`.
  - `LinkStoresAccountAndExpiry`: also `UpdatedBy` is the user, and the avatar is served
  - `TwoUsersLinkDifferentAccounts`: each user sees only their own account
  - `TwoUsersLinkSameAccount`: both links are stored, and unlinking one keeps the other with its avatar
  - `StateOfOtherUserIsRejected`
  - `TokenIsStoredEncryptedAndNeverExposed`: the column does not contain the token but decrypts to it; no response and no log entry contains token, code or client secret
  - `LinkWithoutUsableAvatarSucceeds`: failed download, no image, another host and no address at all
  - `LinkingAgainReplacesAccount`, `UnlinkRemovesAccount`: fields and old avatar
  - `FailedExchangeKeepsExistingLink`
  - `LinkEndpointsRequireUserAndCsrfHeader`
- `Features/Settings/SystemSettingsEditorTests` / `SystemSettingsApiTests`: unchanged; they prove that extracting the redirect URL changes nothing.
- `Data/TsundokuDbContextTests`: exists, fails without the migration.

`Tsundoku.Client.Tests`:

- `Features/Orders/OrderDetailPageTests`, `CreateOrderPageTests`, `Features/Volumes/VolumeDetailPageTests`, `Features/Series/SeriesDetailPageTests`: unchanged; their tests for the lock prove that extracting `ControlLock` changes nothing. Extract it before the section is written.
- `Features/Sync/CollectionCalendarTests`: `GetDate` uses the configured time zone around midnight.
- `Features/AniList/AniListLinkClientTests`: success and failure of the three calls.
- `Features/Settings/AniListLinkSectionTests` (`FakeTimeProvider`; a helper lets the lock pass, like `OrderDetailPageTests.WaitForUnlockAsync`):
  - every state of the table above; loading after the connection returns
  - `LinkOpensAniList`: navigation with `forceLoad`
  - `DoubleTapOnLinkStartsOnce`: a second tap directly after the navigation sends no second request; after the lock a new start is possible
  - `UnlinkAsksForConfirmation`: no request before the confirmation, and none at all after "Cancel"
  - `DoubleTapDoesNotUnlink`: after a tap on "Unlink" the confirming button is disabled, and clicking it sends nothing; after 1 second it sends the request
  - `DoubleTapOnCancelDoesNotOpenAniList` and `DoubleTapOnConfirmationDoesNotOpenAniList`: the link button that appears is locked
  - `FailedUnlinkIsReported`, `FailedStartIsReported`
  - `OutcomeIsShownOnce`: every outcome shows its message and the query is removed; `Linked` without an account and unknown values show nothing
  - `NextActionRemovesOutcome`: the message disappears after a tap on "Unlink" and is not back after unlinking
  - `ExpiryFollowsTimeZoneOfCollection`: rendered before the time zone is known, the date changes once the store receives it
- `Features/Settings/SettingsPageTests`: the constructor stubs `GET /api/anilist/link`. `ChangingLanguageStoresItAndReloads` expects a single request in total and has to select the `PUT` request instead; the assertion on its body stays.

## Out of scope

- Reading progress, and what unlinking does to it: #31
- Expiry reminder: #47
- Avatars in the volume grid: #32
- Updating name and avatar without linking again
- Revoking the token at AniList when unlinking: its documentation describes no endpoint for it

## Open questions

_None._

## Notes

- **Checked against AniList on 2026-12-31** (for `01-planner.md`, not repeated): the documentation confirms the endpoints, the JSON fields of the token request, one year of validity and no refresh. It mentions neither `state`, `expires_in` nor the redirect after a denial. A request to the authorization endpoint without a session kept `state` in the redirect to the AniList login. That `state` returns after the approval, and what a denial sends, could not be checked without a registered API client. If a denial returns without `error`, the user sees `InvalidState` or `Failed`, and nothing is stored. One real link should be made before or right after the merge.
- **Checked with the installed SDK (11.0.101):** `Cookies.Delete(name)` writes neither `Secure` nor `HttpOnly`; `Cookies.Delete(name, options)` writes the attributes and leaves out `MaxAge`, so the options for creating the cookie can be passed unchanged. A `CancellationTokenSource` with a `TimeProvider` creates its timer there, so the fake clock controls the limits.
- **Log:** `appsettings.json` limits `Microsoft.AspNetCore` to warnings, so the URL of the callback with `code` is not logged with the shipped configuration.
- **Other host:** the cookie belongs to the host the user started on. If it differs from the public base URL, the return ends with `InvalidState`. The sign-in has the same limitation.
- **Signing out during a link:** a pending link stays valid for up to 15 minutes in the same browser after a sign-out and only affects the user who started it. Accepted.
- **Published service worker:** it already leaves `/api/` to the server, so the return reaches the callback.
- Docker is not available here, so the integration tests have to be proven by CI. The time limit on the redirect is also covered by a unit test; that it keeps an existing link, and the limit of the avatar, need the database.

## Revision

This handover replaces `02-planner.md` and holds the whole plan. Findings of `03-plan-reviewer.md`:

| # | Severity | Addressed by |
|---|---|---|
| 1 | blocking | *Client, protection against a double tap*: the lock of `CollectionPage` becomes `ControlLock` and also protects the section. Tests `DoubleTapDoesNotUnlink`, `DoubleTapOnCancelDoesNotOpenAniList`, `DoubleTapOnConfirmationDoesNotOpenAniList`, `DoubleTapOnLinkStartsOnce` with `FakeTimeProvider`. Concept 10 mentions the lock |
| 2 | blocking | `AniListLinkService` states that both limits use `TimeProvider` and how a limit differs from a cancelled request. Tests `ExceededTimeLimitIsReported` (unit), `ExceededTimeLimitKeepsExistingLink` and `SlowAvatarIsLeftOut` (integration), `CallbackWithoutCodeIsReported` (unit, both inputs, no request to AniList). `LinkWithoutUsableAvatarSucceeds` names its causes |
| 3 | note | Creating and deleting the cookie share their attributes; `CallbackWithoutCodeIsReported` checks the deletion, `InvalidStateIsRejected` that a wrong `state` keeps the cookie |
| 4 | note | *Client, expiry date*: the section renders again on `CollectionStore.Changed`; test `ExpiryFollowsTimeZoneOfCollection` |
| 5 | note | *Client, linking and messages*: the message disappears with the next action (`NextActionRemovesOutcome`), and the statement on crafted links is corrected |
| 6 | note | Only `large` is requested, without a fallback |
| 7 | note | *Descriptions in the code that become wrong* and `docs/architecture.md`, section *Covers*. The search also found `AniListClient`, the `returns` text of `AddFromUrlAsync` and the first sentence of the section *AniList* |

Also changed, found while revising:

- A second tap on the link button after the navigation has started could replace the cookie of the page being opened and end in `InvalidState`; see *Client, linking and messages*.
- `docs/architecture.md`: the statement that the API is authenticated by default is in step 6 of the pipeline, not in step 5.

The answers of the maintainer in `00-lead.md` stay folded in: the same account for two users (no unique index, concept 6.2, `TwoUsersLinkSameAccount`), the inline confirmation (state table, concept 8.1 and 10), and the exception in concept 11.

## Follow-up candidates

- Already recorded in `00-lead.md`: #74 describes unused covers as images "no series or volume" refers to. With this change, `AppUser.AniListAvatarImageId` is a third reference: the cleanup must not remove avatars in use. The issue should be extended.
