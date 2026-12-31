Role: plan-reviewer
Commit: df2e157c692ee5ede1f7292df185b7e36ae159ed
Verdict: revise

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Approach, rules 2 and 4; Notes, "Two users saving at the same time" | Saving an outdated form can delete the AniList client secret although nobody cleared the client ID. A page opened before AniList was configured holds an empty client ID. If the client is configured on another device in the meantime and only the time zone is then saved on the first page, the empty ID counts as emptied, and ID and secret are removed with a success message. This contradicts maintainer answer 1, where only clearing the ID removes them. The note only says that an outdated form "restores those two values" and does not mention the deletion, which the app cannot undo because the secret is write-only. | Rule 2 compares the request with the current effective values, not with what the user saw. The form always sends the client ID it was loaded with (Notes). The page only loads on opening, after a failed load, or on reconnecting while nothing is loaded, so an app left open keeps the old state. | Let the server tell "not changed by the user" from "cleared", for example a client ID and time zone that are only sent if they differ from the loaded values, with a missing value meaning "keep". This also stops an outdated form from restoring the old ID or time zone. Add a server test (an untouched, empty client ID keeps a client stored in the meantime) and a page test (untouched values are not sent as changes), and correct the note. |
| 2 | note | Localization, `AniListClientIdHint` | If the client secret is overridden but the ID is not, the hint promises that clearing the field removes the secret, which rule 3 prevents. | Rule 3 applies to the removal in rule 4; the hint only depends on the ID. | Accept it, or show the hint only if neither is overridden. |
| 3 | note | Approach, rules 3 and 4 | If the client ID is overridden with an empty value, entering a secret gives `MissingAniListClientId` for a field that is locked. | A probe with `WebApplication.CreateBuilder` and an empty `General__TimeZone` showed that the environment provider has the key with an empty value, so the setting counts as overridden. | Rare. Decide it consciously, for example by not raising this error for an overridden ID. |
| 4 | note | Approach, rule 5 | A changed client ID is accepted together with the secret stored for the old ID. AniList issues ID and secret as a pair, so the result is usually unusable, and the user only notices when linking an account. | Rule 5 only demands a secret if none is stored. | It follows from answer 1 ("leave empty to keep"), so no change is required. A sentence in `docs/anilist.md` to enter both when switching the application would do. |
| 5 | note | Tests, `SystemSettingsEditorTests` | `SystemSettingsConfigurationTests.CreateHost` is not sufficient as it stands: the editor needs `SystemSettingsService`, whose constructor needs an `IDataProtectionProvider`. | `CreateHost` only calls `AddTsundokuSystemSettings` on an empty builder, which does not register data protection. | Register data protection in the test host. |

## Previous findings

_N/A._

## Maintainer questions

_None._ Finding 1 has a solution within answer 1.

## Checked

- **Coverage:** the scope and all five acceptance criteria of #29 are mapped to named tests or, for the language criterion, to the review. The out-of-scope items are stated and reasoned; #30 and #33 are open and own them.
- **Premise:** read `SystemSettingsService`, `SystemSettingKeys`, the options, the configuration provider, the setup endpoints and client, `TsundokuOpenIdConnectEvents`, `ChangeFeedService`, `SyncService`, `CollectionStore`, `CollectionCalendar`, `AddSeriesPage`, `ClientTestContext` and the test classes the plan names. They exist and behave as described. #8 and #10 are closed. `SyncService.PullAsync` always sends a new request after earlier calls, so the pull after saving returns the new time zone.
- **Override detection:** in a probe on .NET 11.0.101, the `IConfiguration` of the built `WebApplication` is an `IConfigurationRoot`; for a value that is only stored, no other provider has the key, not even the chained one.
- **Time zones:** the same probe returned 419 distinct IDs, all with `HasIanaId`, including `UTC`, `Europe/Berlin` and `Asia/Tokyo`, but not `Europe/Kiev`. A lookup accepts `W. Europe Standard Time` and `europe/berlin`, as rule 7 says. The Dockerfile of the .NET 11 `resolute-chiseled-extra` base image on the nightly branch of `dotnet-docker` installs `tzdata_zoneinfo`, and the `tzdata` slices of Ubuntu 26.04 contain `zone.tab` in `tzdata_config`. The pinned image itself was not checked, because Docker is not available.
- **Concept:** compared with 4.2, 5.1 to 5.3, 6.2, 8.1, 9, 10 and 12.1. The changes are listed in the plan. Online-only follows from 6.2, because system settings are never synchronized.
- **Conventions:** no model change, no environment variable, no component injecting `SyncService` or `HttpClient`, secrets encrypted by the existing service, all texts in both languages.
- **Tests:** compared with the rules and criteria. Behavior that needs the database has integration tests. The case of finding 1 is not covered.
- **Simplicity:** the endpoint and client follow the setup wizard; `SystemSettingOverrides` is needed for answer 2. No dependency is added.
- **Open questions:** both answers in `00-lead.md` are folded in, except for the case in finding 1.
- **AniList facts:** the button label and the statement that applications cannot be deleted match `docs.anilist.co/guide/auth`. The exact match of the redirect URL was not checked.

## Follow-up candidates

_None._
