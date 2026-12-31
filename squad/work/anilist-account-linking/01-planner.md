Role: planner
Commit: 6f2f8628f0d4ed5133d111ee20853f46877224ea
Verdict: open questions

## Goal

Every user can link their own AniList account on `/settings`. The app sends the browser to AniList, and after the approval the user is back on `/settings` and sees the name and avatar of the linked account and the date the link expires. The user can link again (also with another account) and unlink. The access token is stored encrypted and never reaches the browser or the log. Reading the progress with this token is #31.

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

- `ApiPaths.IsAniListCallbackRequest(HttpRequest)`: `GET` and exactly `AniListCallback`. `AntiCsrfMiddleware` exempts it next to the covers; update its remarks and those of `UseTsundokuAntiCsrf`.
- `ApiExtensions` calls `MapAniListLinkEndpoints`.

### Server, `Features/AniList`

- `AniListLinkEndpoints`
  - `GET /anilist/link` → `AniListLinkResponse`; `401` if the user no longer exists, as in `AccountApiEndpoints`.
  - `POST /anilist/link` → `200` with `AniListLinkStartResponse`, or `409` if the client ID or secret is missing.
  - `DELETE /anilist/link` → `204`, also if nothing is linked.
  - `GET /anilist/callback` (`AllowAnonymous`; `code`, `state`, `error` optional) → redirect with the outcome, `Cache-Control: no-store`.
- Order in the callback:
  1. `error=access_denied` → `Denied`, whatever the `state`; nothing is changed.
  2. No matching pending link → `InvalidState`. The cookie stays, so an old tab does not destroy a newer attempt.
  3. Matching pending link: delete the cookie. No `code` or another `error` → `Failed`.
  4. Set `HttpContext.User` to a principal with the claim `TsundokuClaimTypes.UserId` of the pending link, so that `HttpContextAuditUserProvider` records the user in `UpdatedBy` (concept 6.1) instead of the system.
  5. `AniListLinkService.CompleteAsync` → `Linked` or `Failed`.
- `AniListLinkStateProtector` (singleton): creates and reads the pending link (`AniListPendingLink`); purpose `Tsundoku.AniListLinkState`.
- `AniListLinkService` (scoped)
  - `GetAsync`, `CompleteAsync`, `UnlinkAsync`; public constant `TokenProtectorPurpose = "Tsundoku.AniListToken"`, following `SystemSettingsService`.
  - `CompleteAsync`: redeem the code, load the viewer, download the avatar, then load the user and save everything with one `SaveChangesAsync`. No transaction is open during the requests.
  - Code and viewer together get 60 seconds, waiting for the avatar 10 seconds. A rate limit could otherwise keep the user on a blank page for longer than the proxy timeout of 100 seconds in `docs/operations.md`.
  - `Failed`: `AniListException`, the 60 seconds are over (this arrives as `OperationCanceledException`, because `ReportFailuresAsync` passes on a cancellation of the caller), missing client settings, a missing user, `DbUpdateConcurrencyException`. A cancelled request of the browser is not caught.
  - No usable avatar (`CoverImageException`, 10 seconds over, no `https` address below `https://s4.anilist.co/`) → the account is linked without one.
  - Linking again replaces all fields and soft-deletes the old avatar. Unlinking clears all AniList fields and soft-deletes the avatar. Never `ExecuteUpdate` or `ExecuteDelete`.
- `AniListOAuthClient` (typed client, base address `https://anilist.co`)
  - `CreateAuthorizationUrl(clientId, redirectUrl, state)` → `/api/v2/oauth/authorize` with `response_type=code`.
  - `RedeemCodeAsync(code, redirectUrl, cancellationToken)` → `POST /api/v2/oauth/token` as JSON (`grant_type=authorization_code`, client ID, client secret, redirect URL, code) → access token and lifetime.
  - No retry, because a code can be used once. No rate limit handler, because `AniListRateLimiter` belongs to the GraphQL host. Timeout 30 seconds, no redirects, limited response size.
  - A failure becomes an `AniListException` with the status code only; bodies are never logged.
  - Lifetime: `expires_in` if it is positive, otherwise 365 days. The documentation of AniList guarantees one year but does not mention the field.
- `AniListClient.GetViewerAsync(accessToken, cancellationToken)` with `AniListQueries.Viewer` (`Viewer { id name avatar { large medium } }`) → `AniListAccount` (ID, name, avatar address). `SendAsync` gets an optional access token for the `Authorization: Bearer` header. Uses the existing pipeline: the query is read-only, so its retries are safe.
- `AniListRedirectUrl.Create(GeneralOptions, HttpRequest)`: extracted from `SystemSettingsEditor.GetSettings`, which uses it from now on. The URL shown for registration and the one sent to AniList are then always identical, which AniList requires.
- New types in `Protocol`: token request, token response, viewer data, viewer, avatar.
- `AddTsundokuAniList` registers the new services.

### Server, avatar

The avatar is stored as a `CoverImage` through `CoverImageService.AddFromUrlAsync` and shown with `GET /api/covers/{id}`. The browser must not load it from AniList (`img-src 'self'`, concept 8.1). This reuses validation, download limits, serving and the existing CSRF exemption for images, and #32 can show the same avatars. A proxy endpoint like the one for search covers would need another exemption and would depend on AniList for every display. The avatar is a snapshot from the time of linking.

### Shared, `Features/AniList`

- `AniListLinkResponse`: `IsConfigured`, `Account` (`AniListLinkedAccountResponse?`: `UserName`, `AvatarImageId?`, `ExpiresAt`)
- `AniListLinkStartResponse`: `AuthorizationUrl`
- `AniListLinkOutcome`: `Linked`, `Denied`, `InvalidState`, `Failed`, plus a constant for the query parameter `aniList`

The token and its existence as a value are part of no response.

### Client

- `Features/AniList/AniListLinkClient`: `GetAsync`, `StartAsync`, `UnlinkAsync`; reports failures as a result like `SystemSettingsClient` and handles the same exceptions. Registered in `Program.cs` and `ClientTestContext`. The page may use it directly: linking is online-only and not part of the collection, like the system settings.
- `Features/Settings/AniListLinkSection` (`.razor` and `.razor.cs`): a card on `SettingsPage` between account and about. `SettingsPage` stays small.

| State | Shown |
|---|---|
| Loading / loading failed | `LoadingIndicator` / message with "Try again" |
| API client missing, nothing linked | Hint with a link to `/settings/system`, no link button |
| Not linked | Introduction, button "Link AniList account" |
| Linked | Avatar, name, "Valid until", buttons "Link again" and "Unlink" |
| Expired | As linked, with a notice instead of "Valid until" |
| API client missing, account linked | As linked, with the hint instead of "Link again" |
| Unlinking | Inline confirmation in the style of `DeleteOrderConfirmation` (see question 2) |
| Offline | `Common.OnlineOnly`, controls disabled with a `fieldset`; loads when the connection returns, like `SystemSettingsPage` |

- "Link" calls `StartAsync` and then `NavigateTo(url, forceLoad: true)`. The controls are unlocked after this call: a page the browser restores with the back button would otherwise stay locked.
- Outcome: read from the query once, kept in a field, then the query is removed with `NavigateTo("settings", replace: true)` so that a reload does not repeat the message. Unknown values are ignored. `Linked` is only shown if the loaded data contains an account, so a crafted link cannot claim success.
- "Link again" is always available, because a token cannot be refreshed and #47 needs this action.
- The expiry date uses the configured time zone. `CollectionCalendar` gets `GetDate(DateTimeOffset)`, and `Today` uses it.
- `app.css`: a small block for the round avatar next to the text. No inline styles. Long names wrap (`overflow-wrap: anywhere`).

### Layout check

Required by the maintainer: Chromium with a stubbed API, phone and desktop width, `de` and `en`. States to check: not linked, API client missing, linked with avatar and a long name, linked without avatar, expired, confirmation, one outcome of success and one of failure, offline. `SettingsPage` is the only changed page; `/settings/system` changes only on the server.

## Data and migrations

- `AppUser`, all optional: `AniListUserId` (`int`), `AniListUserName` (max. 100), `AniListAvatarImageId` (foreign key to `CoverImage`), `AniListTokenEncrypted` (text), `AniListTokenExpiresAt`. The user counts as linked if `AniListTokenEncrypted` is set.
- Migration `AddAniListAccount`. No new table: `app_users` already has its change-sequence trigger.
- No index on `AniListUserId` with the recommended answer to question 1; otherwise a unique index that ignores empty values and tombstones.
- The change feed does not contain users (concept 9), so nothing changes there.
- The summary of `CoverImage` names the avatar as a further use.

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
  - 6.2: the new fields of `AppUser`; `CoverImage` also holds avatars; users may share an AniList account (or not, see question 1).
  - 8.1: flow, pending link in the cookie with its 15 minutes, outcomes, avatar as a snapshot, linking again, unlinking (removes the token from Tsundoku only).
  - 10: content of the AniList section on `/settings`.
  - 11: the callback is the second exception from the `X-CSRF` header and, besides the setup API, from the required sign-in, with the reason and what protects it; the additional cookie.
- `docs/architecture.md`: steps 3 and 5 of the request pipeline; a part on account linking in the AniList section.
- `docs/anilist.md`: how a user links, links again and unlinks; that access can be revoked at AniList as well; that existing links stay when the API client changes.

## Tests

Test-first, in this order. Tests marked (I) need the database and run in CI only.

- `Tsundoku.Server.Tests`, `Infrastructure/Api/ApiPathsTests`: the callback is recognized for `GET` only and only for the exact path.
- `Features/AniList/AniListLinkStateProtectorTests`: the created `state` is accepted and returns user and redirect URL; rejected are another, an empty and a missing `state`, a missing or modified cookie value, and a pending link older than 15 minutes; two calls create different states.
- `Features/AniList/AniListOAuthClientTests`: parameters and encoding of the authorization URL; body of the token request; lifetime from `expires_in` and the fallback; error status, invalid JSON and a missing token become `AniListException`; exactly one request is sent after a `500`; neither code, secret nor response body appears in the log.
- `Features/AniList/AniListClientTests`: the viewer is mapped, the request carries the token, the requests for search and media carry none, `401` becomes `AniListException`.
- `Features/AniList/AniListLinkEndpointsTests` (test server without a database connection, `AntiCsrfMiddleware` included):
  - `StartReturnsAuthorizationUrl`: `state`, redirect URL and the attributes of the cookie
  - `StartWithoutApiClientIsRejected`: `409`
  - `InvalidStateIsRejected`: missing, wrong and expired; redirect with `InvalidState`, no request to AniList
  - `DeniedAccessIsReported`
- `Features/AniList/AniListLinkApiTests` (I): `FakeAniListServer` gets a method to serve `AniListOAuthClient`; one instance for OAuth, one for GraphQL. The return is sent **without** the authentication cookie and `X-CSRF`, only with the cookie of the pending link, because the test client does not enforce `SameSite`.
  - `LinkStoresAccountAndExpiry`: also `UpdatedBy` is the user, and the avatar is served
  - `TwoUsersLinkDifferentAccounts`: each user sees only their own account
  - `StateOfOtherUserIsRejected`
  - `TokenIsStoredEncryptedAndNeverExposed`: the column does not contain the token but decrypts to it; no response and no log entry contains token, code or client secret
  - `LinkWithoutUsableAvatarSucceeds`
  - `LinkingAgainReplacesAccount`, `UnlinkRemovesAccount`: fields and old avatar
  - `FailedExchangeKeepsExistingLink`
  - `LinkEndpointsRequireUserAndCsrfHeader`
  - a test for question 1: the second user with the same AniList account is linked (or rejected)
- `Features/Settings/SystemSettingsEditorTests` / `SystemSettingsApiTests`: unchanged; they prove that extracting the redirect URL changes nothing.
- `Data/TsundokuDbContextTests`: exists, fails without the migration.
- `Tsundoku.Client.Tests`, `Features/AniList/AniListLinkClientTests`: success and failure of the three calls.
- `Features/Settings/AniListLinkSectionTests`: every state of the table above; `LinkOpensAniList` (navigation with `forceLoad`); every outcome shows its message and the query is removed; `Linked` without an account and unknown values show nothing; unlink with confirm, cancel and failure; loading after the connection returns.
- `Features/Settings/SettingsPageTests`: the constructor stubs `GET /api/anilist/link`. `ChangingLanguageStoresItAndReloads` expects a single request in total and has to select the `PUT` request instead; the assertion on its body stays.
- `Features/Sync/CollectionCalendar` tests: `GetDate` uses the configured time zone around midnight.

## Out of scope

- Reading progress, and what unlinking does to it: #31
- Expiry reminder: #47
- Avatars in the volume grid: #32
- Updating name and avatar without linking again
- Revoking the token at AniList when unlinking: its documentation describes no endpoint for it

## Open questions

1. **May two Tsundoku users link the same AniList account?** The issue only requires that two different accounts are possible.
   - **A: allowed (recommended).** Two people who share an AniList account can both use it. If AniList was still signed in with the other person's account, the wrong account gets linked; the page shows its name and avatar, and "Link again" corrects it.
   - **B: rejected.** This mistake is reported with a message of its own. Sharing an account is not possible. Costs a unique index, a further outcome and its texts.
2. **Does unlinking ask for confirmation?**
   - **A: yes, inline as for deletions and cancellations (recommended).** Protects against a mistaken tap; undoing one means going through AniList again.
   - **B: no.** One tap less; linking again is possible at any time.

## Notes

- **Exceptions in concept 11:** the concept names covers as the only exception from `X-CSRF` and the setup API as the only anonymous one. The callback path fixed in 8.1 cannot work under both rules, whatever the implementation. The plan therefore treats this as a necessary addition and not as a question; the lead may want to mention it to the maintainer.
- **Checked against AniList on 2026-12-31:** the documentation confirms the endpoints, the JSON fields of the token request, one year of validity and no refresh. It mentions neither `state`, `expires_in` nor the redirect after a denial. A request to the authorization endpoint without a session kept `state` in the redirect to the AniList login. That `state` returns after the approval, and what a denial sends, could not be checked without a registered API client. If a denial returns without `error`, the user sees `InvalidState` or `Failed`, and nothing is stored. One real link should be made before or right after the merge.
- **Other host:** the cookie belongs to the host the user started on. If it differs from the public base URL, the return ends with `InvalidState`. The sign-in has the same limitation.
- **Signing out during a link:** a pending link stays valid for up to 15 minutes in the same browser after a sign-out and only affects the user who started it. Accepted.
- **Published service worker:** it already leaves `/api/` to the server, so the return reaches the callback.
- Docker is not available here, so the integration tests have to be proven by CI.
- The prompt contained no intended solution. `00-lead.md` lists the two facts on the callback from #108; both were confirmed in `AntiCsrfMiddleware` and `TsundokuAuthenticationServiceCollectionExtensions`.

## Revision

_N/A._

## Follow-up candidates

- #74 describes unused covers as images "no series or volume" refers to. With this change, `AppUser.AniListAvatarImageId` is a third reference: the cleanup must not remove avatars in use. The issue should be extended.
