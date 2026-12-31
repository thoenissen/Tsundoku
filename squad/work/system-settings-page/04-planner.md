Role: planner
Commit: 385c7e809d7d2089da7a36b7286b2ec941fba2a0
Verdict: plan ready

## Goal

Any signed-in user can open `/settings/system` and enter the AniList client ID and secret, the Google Books API key and the time zone. The page shows the redirect URL to register at AniList. A saved value applies at once on the server; a changed time zone also applies at once in the app that saved it. Stored secrets are never shown: the page only says that one is stored, and they can be replaced or removed. Saving changes only what the user edited, so a page that has been open for a while does not undo a change made on another device. A setting fixed by the server configuration is shown as locked. `docs/anilist.md` explains how to register the AniList application.

## Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| Saved settings take effect without restart | `SystemSettingsEditor` writes through the existing `SystemSettingsService.SetAsync`, which reloads the configuration; `SystemSettingsClient` pulls after a changed time zone | `SystemSettingsApiTests.SavedSettingsTakeEffectWithoutRestart`, `SystemSettingsClientTests.ChangedTimeZoneIsPulled` |
| Secrets are never sent back to the browser | `SystemSettingsResponse` has only "is stored" flags for the two secrets; errors carry only an enum value | `SystemSettingsEditorTests.ResponseContainsNoSecret`, `SystemSettingsApiTests.SecretsAreNeverReturned` |
| English code, comments, documentation | All new files | Review |
| Formatted, warning-free, tests | Whole change | `reihitsu-format --check`, build, CI |
| New UI texts in `en` and `de` | Keys under [Localization](#localization-and-configuration) | Existing `SharedResourcesTests.EveryKeyExistsInAllLanguages`, `KeysUsedInComponentsExist`; new `EverySystemSettingsErrorHasText` |
| Scope: page shows the callback URL to register | `AniListRedirectUrl` in the response, built by the server | `SystemSettingsApiTests.RedirectUrlUsesPublicBaseUrl`, `SystemSettingsPageTests.RedirectUrlIsShown` |
| Maintainer answer 1: stored secrets are kept, replaced or removed with "Save" | Rules 1, 2 and 4 to 6 of `SystemSettingsChangeBuilder`; the page sends only edited values; hints and checkbox on the page | `SystemSettingsChangeBuilderTests`, `SystemSettingsApiTests.SecretsCanBeRemoved`, `SystemSettingsApiTests.MissingValuesAreKept`, `SystemSettingsPageTests` |
| Maintainer answer 2: an overridden setting is locked and says why | `SystemSettingOverrides`, `OverriddenSettings`, rule 3 | `SystemSettingOverridesTests`, `SystemSettingsApiTests.OverriddenSettingIsNotStored`, `SystemSettingsPageTests` |
| Scope: time zone from the IANA list | `TimeZoneCatalog` | `TimeZoneCatalogTests`, `SystemSettingsChangeBuilderTests` |

## Approach

The page is online-only and has its own client service and endpoint, like the setup wizard (`SetupClient`, `SetupEndpoints`). System settings are not synchronized entities (concept 6.2), so they are no command and do not enter the store.

### Shared: `src/Tsundoku.Shared/Features/Settings` (new)

- `SystemSettingsResponse`: `AniListRedirectUrl`, `AniListClientId` (nullable), `HasAniListClientSecret`, `HasGoogleBooksApiKey`, `TimeZone`, `TimeZones` (list of IDs), `OverriddenSettings` (list of `SystemSettingsField`).
- `UpdateSystemSettingsRequest`: `AniListClientId`, `AniListClientSecret`, `GoogleBooksApiKey`, `RemoveGoogleBooksApiKey`, `TimeZone`. All strings are nullable. For the client ID and the time zone, `null` or a missing property means "not edited, keep", while an empty client ID means "cleared by the user". For the two secrets, any blank value means "keep". The XML documentation comments state this.
- `SystemSettingsField` (`AniListClientId`, `AniListClientSecret`, `GoogleBooksApiKey`, `TimeZone`), `SystemSettingsError` (`MissingAniListClientId`, `MissingAniListClientSecret`, `UnknownTimeZone`), `SystemSettingsErrorResponse`. Both enums use `JsonStringEnumConverter` as `SetupError` does.

### Server

- `Infrastructure/Settings/SystemSettingOverrides` (new, singleton): `bool IsOverridden(string key)`. True if a provider of the `IConfigurationRoot` other than `SystemSettingsConfigurationProvider` has the key. The stored provider has the lowest priority, so any other one wins.
- `Infrastructure/Settings/GeneralOptions`: add `TryGetPublicOrigin(out string origin)`, moved unchanged from the private method of `TsundokuOpenIdConnectEvents`, which then calls it. The sign-in and the AniList redirect URL thus follow one rule.
- `Infrastructure/Api/ApiPaths`: add `AniListCallback = Prefix + "/anilist/callback"`. The endpoint itself belongs to #30.
- `Features/Settings` (new):
  - `TimeZoneCatalog` (static): the IDs of `TimeZoneInfo.GetSystemTimeZones()` with `HasIanaId`, ordinal order; `GetIds(string current)` adds the current value if it is missing (an alias such as `Europe/Kiev` is valid but not listed).
  - `SystemSettingsChangeBuilder` (static, pure, like `SetupRequestValidator`): `SystemSettingsError? Build(UpdateSystemSettingsRequest request, SystemSettingsResponse current, out IReadOnlyList<SystemSettingChange> changes)`.
  - `SystemSettingsEditor` (singleton): `GetSettings(HttpRequest)` reads the effective values from `IOptionsMonitor`; `UpdateAsync` builds the changes and calls `SetAsync` once if there are any.
  - `SystemSettingsEndpoints`: `GET /api/settings/system` returns the response. `PUT /api/settings/system` returns `200` with the new state, or `400` with `SystemSettingsErrorResponse`. Both inherit the required sign-in and the anti-CSRF header of the `/api` group.
  - `SettingsExtensions`: registers the editor and the overrides; called in `Program.cs`. Map the endpoints in `ApiExtensions.MapTsundokuApi`.
- The redirect URL is the public origin plus `ApiPaths.AniListCallback`. Without a public base URL the origin comes from the request (`{Scheme}://{Host}{PathBase}`), as in `SetupEndpoints.GetStatus`.

Rules of `SystemSettingsChangeBuilder`:

1. All values are trimmed. A client ID or time zone that is `null` is kept; an empty or blank client ID counts as cleared; a blank secret is kept.
2. Only differences to the current effective values become changes. Saving the time zone therefore neither stores untouched defaults nor fails because of an incomplete AniList client. Repeating a request whose response was lost is harmless.
3. A value for an overridden setting is discarded before the other rules run, as if it had not been sent, including the removals in rules 4 and 6. An overridden setting therefore never becomes a change. An error never names a locked field: `MissingAniListClientId` is not raised if the ID is overridden, `MissingAniListClientSecret` not if the secret is overridden. This matters for a setting overridden with an empty value.
4. A cleared client ID removes the ID and the secret. The removal of the secret does not depend on `HasAniListClientSecret`, so a stored secret that can no longer be decrypted disappears as well. A new secret while the resulting ID (sent, otherwise effective) is empty is `MissingAniListClientId`, and nothing is changed.
5. If the ID changed to another value and no secret is stored or entered: `MissingAniListClientSecret`. The setup wizard treats a missing ID or secret as an error in the same way.
6. A new API key replaces the stored one and wins over `RemoveGoogleBooksApiKey`; the flag alone removes it.
7. A time zone that was sent and differs from the current one must be in `current.TimeZones` (ordinal), otherwise `UnknownTimeZone`. A lookup alone is not enough: on Linux `TimeZoneInfo` also accepts `W. Europe Standard Time` and `europe/berlin`.

The server cannot tell "cleared" from "was already empty when the page was opened" by comparing with the current values, so the request has to say it (rule 1).

### Client: `src/Tsundoku.Client/Features/Settings`

- `SystemSettingsClient` (new, scoped, registered in `Program.cs`): `GetAsync` and `SaveAsync`, both returning `SystemSettingsResult` (`Status` `Succeeded` / `Rejected` / `Failed`, `Settings`, `Error`; status enum `SystemSettingsResultStatus`). Connection failures and unreadable bodies become `Failed`, as in `SetupClient`. After a successful save, if the returned time zone differs from `CollectionStore.TimeZone`, it awaits `SyncService.PullAsync()`; a failed pull does not make the save fail. The call sits here because components must not inject `SyncService` (`DataAccessConventionTests`).
- `SystemSettingsPage.razor` (replaces the placeholder) and `SystemSettingsPage.razor.cs` (new):
  - The heading renders at once. Then loading indicator, load failure with "Try again", or the form.
  - One form with one "Save" button, as in the setup wizard, and three cards: AniList (redirect URL in a `callout` with `code`, client ID, secret), Google Books (key, checkbox to remove a stored key), time zone (native `select`).
  - The page keeps the last loaded `SystemSettingsResponse` and compares the trimmed input with it when saving:
    - Time zone: sent only if it differs from the loaded value, otherwise `null`.
    - Client ID: sent if it differs from the loaded value or if a client secret is entered, otherwise `null`. A cleared field is sent as an empty string, never as `null`; a loaded `null` and an empty field are equal. The ID goes along with a new secret because AniList issues them as a pair: the server then stores exactly the pair the user sees, even if another device changed or removed the ID in the meantime.
    - After a successful save, the returned response becomes the new basis and fills the fields. After a rejection or failure, the basis and the input stay.
  - Stored secrets: the field stays empty with the hint `SystemSettings.SecretStored`. Clearing the client ID removes ID and secret; a hint at the client ID says so, but only if an ID is stored and neither the ID nor the secret is overridden, because an overridden secret is not removed. The checkbox for the Google Books key only shows if a key is stored. Nothing happens before "Save".
  - Secret inputs are `type="password"`, `autocomplete="new-password"`, always start empty and are cleared after a successful save, together with the checkbox.
  - Overridden fields are disabled and show the hint `SystemSettings.Overridden` instead of their other hints. The value of an overridden client ID or time zone is shown; an overridden secret stays an empty field. The checkbox is hidden if the key is overridden.
  - One error text above the button, one success text (`role="status"`). No error per field, so the form does not run into the behavior described in #96.
  - Offline: `Common.OnlineOnly` and a disabled `fieldset`, as in `AddSeriesPage`, including `IDisposable` for the connectivity event. If nothing is loaded yet, the page loads when the connection returns.
  - No double-tap lock: repeating the `PUT` is harmless and the button is disabled while busy.
- CSS only if the browser check shows a need, for example a long redirect URL overflowing on a phone.

Why the server supplies the time zone list: it validates against the same list and uses the value for schedules. The client data could differ.

## Data and migrations

_None._ The table, the keys (`SystemSettingKeys`) and the encryption exist.

## Localization and configuration

No new settings and no environment variables. New keys in `SharedResources.resx` and `SharedResources.de.resx`:

| Key | en | de |
|---|---|---|
| `SystemSettings.AniList` | AniList | AniList |
| `SystemSettings.AniListIntro` | Create an application with this redirect URL in the developer settings of AniList. Then enter its client ID and client secret here. | Erstelle in den Entwicklereinstellungen von AniList eine Anwendung mit dieser Redirect-URL. Trage danach ihre Client-ID und ihr Client-Secret hier ein. |
| `SystemSettings.RedirectUrl` | Redirect URL | Redirect-URL |
| `SystemSettings.AniListClientId` | Client ID | Client-ID |
| `SystemSettings.AniListClientIdHint` (only if an ID is stored and neither the ID nor the secret is overridden) | Clear this field to remove the client ID and the client secret. | Leere dieses Feld, um Client-ID und Client-Secret zu entfernen. |
| `SystemSettings.AniListClientSecret` | Client secret | Client-Secret |
| `SystemSettings.SecretStored` | A value is stored. Leave the field empty to keep it. | Ein Wert ist gespeichert. Lass das Feld leer, um ihn zu behalten. |
| `SystemSettings.GoogleBooks` | Google Books | Google Books |
| `SystemSettings.GoogleBooksApiKey` | API key (optional) | API-Schlüssel (optional) |
| `SystemSettings.RemoveGoogleBooksApiKey` | Remove the stored API key | Gespeicherten API-Schlüssel entfernen |
| `SystemSettings.TimeZone` | Time zone | Zeitzone |
| `SystemSettings.TimeZoneHint` | Determines the current date, for example whether an ordered volume has been released. | Bestimmt das aktuelle Datum, zum Beispiel ob ein bestellter Band schon erschienen ist. |
| `SystemSettings.Overridden` | Set by the server configuration. It cannot be changed here. | Durch die Serverkonfiguration festgelegt. Hier nicht änderbar. |
| `SystemSettings.Saved` | The settings have been saved. | Die Einstellungen wurden gespeichert. |
| `SystemSettings.LoadFailed` | The settings could not be loaded. Please try again. | Die Einstellungen konnten nicht geladen werden. Bitte versuche es erneut. |
| `SystemSettings.SaveFailed` | The settings could not be saved. Please try again. | Die Einstellungen konnten nicht gespeichert werden. Bitte versuche es erneut. |
| `SystemSettings.Error.MissingAniListClientId` | Enter the client ID of AniList. | Gib die Client-ID von AniList ein. |
| `SystemSettings.Error.MissingAniListClientSecret` | Enter the client secret of AniList. | Gib das Client-Secret von AniList ein. |
| `SystemSettings.Error.UnknownTimeZone` | Select a time zone from the list. | Wähle eine Zeitzone aus der Liste. |

Reused: `Pages.SystemSettings`, `Common.Save`, `Common.TryAgain`, `Common.OnlineOnly`, `Common.PageTitle`.

## Concept and documentation

- `docs/concept.md`
  - 5.1: `GET`/`PUT /api/settings/system`, only edited values are sent and only changed values are stored, so an outdated page does not undo other changes; overridden settings are shown but locked, time zone from the server's IANA list.
  - 5.3: the page only learns whether a secret is stored; how secrets are kept, replaced and removed.
  - 6.2: the sentence "`SystemSetting` is never synchronized to clients; only the value of the time zone is returned with the change feed" needs the addition that the settings page reads the non-secret values through its own endpoint.
  - 9: add the system settings to the online-only features.
  - 10: extend the row `/settings/system`.
- `docs/anilist.md` (new, already referenced by concept 8.1 and 12.1): purpose (only linking accounts needs the client, the search does not); prerequisite public base URL; at <https://anilist.co/settings/developer> choose "Create New Application", enter a name and the redirect URL `https://app.example.com/api/anilist/callback`; enter ID and secret at `/settings/system`; when switching to another AniList application, enter its ID and its secret together, because the page would otherwise keep the secret of the old one; the redirect URL must match exactly, so update it at AniList when the public base URL changes; AniList does not let you delete an application. The last two facts and the button label are from the AniList API documentation (`docs.anilist.co/guide/auth`).
- `docs/architecture.md`: in *Configuration*, the endpoint, the editor and why the client pulls after a changed time zone. In *Path of a pull*, "the only setting returned to clients" becomes "the only setting in the feed".
- `docs/operations.md`, *Configuration*: a bullet for the system settings page with a link to `anilist.md`; overridden settings are locked there.
- `README.md`, *Documentation*: link to `docs/anilist.md`.

## Tests

`tests/Tsundoku.Server.Tests`, without Docker:

- `Features/Settings/SystemSettingsChangeBuilderTests`: one test per rule above, including: a request with all values missing gives no change; a request that repeats the current values gives no change; a missing client ID keeps a stored client (`MissingClientIdKeepsAniListClient`, with only the time zone changed); blank secret keeps it; cleared ID removes both; missing ID and missing secret; a new secret with a cleared ID gives an error and no change; no `MissingAniListClientId` for an ID overridden with an empty value (the secret is stored) and no `MissingAniListClientSecret` for a secret overridden with an empty value; time zone change succeeds with an incomplete stored AniList client; key replaced, removed, and new key wins over removal; Windows ID, wrong casing and blank time zone rejected; unlisted but unchanged time zone accepted; overridden fields give no change, neither for a new value nor for a removal.
- `Features/Settings/TimeZoneCatalogTests`: contains `Europe/Berlin`, `Asia/Tokyo` and `UTC`; ordinal order without duplicates; adds an unlisted current value.
- `Features/Settings/SystemSettingsEditorTests` (host as in `SystemSettingsConfigurationTests.CreateHost`, plus `Services.AddDataProtection()` as in `OpenIdConnectOptionsTests`, because `SystemSettingsService` needs an `IDataProtectionProvider`, plus the registrations of `SettingsExtensions`): `ResponseContainsNoSecret` serializes the response with both secrets set and finds neither value, while both flags are true; overridden settings are listed; the redirect URL uses the public base URL, otherwise the request.
- `Infrastructure/Settings/SystemSettingOverridesTests`: false for a stored value only, true for another source, whether it was added before or after the settings.
- Existing `OpenIdConnectOptionsTests` and `AuthenticationTests.RedirectUrisUsePublicBaseUrl` cover the moved `TryGetPublicOrigin`.

`tests/Tsundoku.Server.Tests/Features/Settings/SystemSettingsApiTests`, `Category=Integration`, set up like `AniListApiTests`:

- `SavedSettingsTakeEffectWithoutRestart`: after one `PUT`, the `IOptionsMonitor` values of the same server, a new `GET` and the time zone in `/api/sync/changes` show the new values.
- `SecretsAreNeverReturned`: the raw bodies of `PUT`, `GET`, a rejected `PUT` and the change feed contain neither secret, nor do the captured logs; the `system_settings` rows are flagged secret and hold no plain text.
- `MissingValuesAreKept`: with an AniList client stored and a time zone set, a `PUT` with only a time zone keeps the rows of ID and secret, and a `PUT` with only an API key keeps the time zone. This is the outdated page of a second device.
- `SecretsCanBeRemoved`: emptying the client ID deletes the rows of ID and secret, the flag deletes the row of the key, and the options are empty afterwards.
- `RedirectUrlUsesPublicBaseUrl`; `OverriddenSettingIsNotStored` (factory with the setting configured); a rejected `PUT` answers `400` with the reason and stores nothing; without a sign-in `401`; without `X-CSRF` `400`.

`tests/Tsundoku.Client.Tests`:

- `Features/Settings/SystemSettingsClientTests`: success, rejection, connection failure, unreadable body; `ChangedTimeZoneIsPulled` and no pull for an unchanged one; a failed pull still reports success.
- `Features/Settings/SystemSettingsPageTests`: `RedirectUrlIsShown`; values and time zones shown; stored secrets give a hint and an empty input; the sent body; secrets cleared and success shown after saving; each error shown and the input kept; load failure and retry; offline notice, disabled form and loading after reconnecting; overridden field disabled with its hint; removal checkbox only with a stored key that is not overridden, and its value in the sent body;
  - what is sent: `UntouchedValuesAreNotSent` (client ID and time zone are `null` if only the API key is entered, both with an empty and with a filled loaded client ID; a value changed and changed back counts as untouched); a cleared client ID is sent as an empty string; an edited time zone is sent without the client ID; a new secret is sent together with the untouched client ID; after a successful save, the returned values are the new basis;
  - the client ID hint is missing if the ID or the secret is overridden.
- `Localization/SharedResourcesTests.EverySystemSettingsErrorHasText`, like `EverySetupErrorHasText`.
- `Infrastructure/ClientTestContext`: register `SystemSettingsClient`. `PageTests` stays valid, because the heading does not wait for the settings.

Browser check from `00-lead.md`: `/settings/system` at phone and desktop width in both languages, with stored secrets, with overridden fields, with an error and offline. Look at the long redirect URL, the `select` and the spacing of the cards inside the form.

## Out of scope

- Callback endpoint, account linking and tokens: #30. Google Books lookup: #33.
- Showing the date of receipt in the configured time zone: #97.
- Checking the credentials against AniList or Google: the issue does not ask for it.
- Changing the Keycloak settings or the public base URL on this page: concept 5.1 assigns them to the setup wizard.

## Open questions

_None._

## Notes

- #8 and #10 are closed. The store, encryption, reload and typed options exist; only `GeneralOptions.TimeZone` and `PublicBaseUrl` have consumers so far. `AniListOptions` and `MetadataOptions` get theirs with #30 and #33, so the effect of those settings can only be shown through `IOptionsMonitor`.
- There are no roles (concept 4.2), so every signed-in user can change these settings.
- For #30: the registered redirect URL is `/api/anilist/callback` (concept 8.1). A browser returning from AniList sends neither `X-CSRF` nor the `SameSite=Strict` cookie, so `AntiCsrfMiddleware` and the required sign-in reject that request today. #30 has to solve this without changing the path, or registered URLs become invalid.
- Time zones in the container: `GetSystemTimeZones()` reads `zone.tab`. Without that file it returned only `UTC` in a local test with .NET 11.0.101; with it, 419 IDs. The Dockerfile of the `resolute-chiseled-extra` base image installs the slice `tzdata_zoneinfo`, which includes `tzdata_config` with `zone.tab` (read in the `dotnet-docker` and `chisel-releases` repositories). This was not checked in a built image, because Docker is not available here.
- Two users, or an outdated page: the page loads when opened, after a failed load, and on reconnecting while nothing is loaded, so an app left open can show old values. Values the user did not edit are not sent and stay as they are on the server, and the page shows the current values after saving. For a value both users edited, the last one wins, as elsewhere. A client that another device configured is removed or replaced only if this user clears or edits the ID or enters a secret.
- If only the client ID is overridden, a stored client secret can be replaced but not removed on the page, because it is removed by clearing the ID. It has no use without the configured ID, so the plan adds no further control. The same holds for a stored secret that was overridden while the ID was cleared.
- A changed client ID is accepted together with the stored secret, although AniList issues them as a pair. This follows from maintainer answer 1 (an empty secret field keeps the stored one). `docs/anilist.md` tells the user to enter both.

## Revision

This plan replaces `02-planner.md`. It addresses `03-plan-reviewer.md` by the number of the finding:

1. **Blocking, an outdated form deletes the AniList client:** the request now tells "not edited" (`null`) from "cleared" (empty). Changed: `UpdateSystemSettingsRequest`, rules 1, 2, 4 and 7, the page item on comparing with the loaded response, concept 5.1, and the note on two users. The page additionally sends the untouched client ID with a new secret. Otherwise a user whose client was removed on another device would get `MissingAniListClientId` while the field shows an ID. New tests: `MissingClientIdKeepsAniListClient`, `MissingValuesAreKept`, `UntouchedValuesAreNotSent` and the cases next to it.
2. **Note, hint with an overridden secret:** the hint only shows if neither the ID nor the secret is overridden.
3. **Note, error for a locked client ID:** not raised for an overridden ID. The secret has the same case, so `MissingAniListClientSecret` is not raised for an overridden secret either (rule 3, with tests).
4. **Note, changed ID with the old secret:** behavior kept, as it follows from maintainer answer 1; `docs/anilist.md` gets the sentence to enter both.
5. **Note, test host:** `SystemSettingsEditorTests` registers data protection.

The maintainer's answers in `00-lead.md` remain implemented as in `02-planner.md`:

- **Stored secret, option A:** rules 1 and 4 to 6, the page item *Stored secrets*, the texts `SecretStored`, `AniListClientIdHint` and `RemoveGoogleBooksApiKey`, and concept 5.3. Finding 1 brings the plan in line with it: only clearing the ID removes ID and secret.
- **Overridden setting, option A:** `SystemSettingOverrides`, `OverriddenSettings`, rule 3, the page item *Overridden fields*, the text `Overridden`, concept 5.1, and `docs/operations.md`.

## Follow-up candidates

_None._
