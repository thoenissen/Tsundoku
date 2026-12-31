Role: plan-reviewer
Commit: 0dc4d7342ea91f54b3de9bd4d9f8aeeca2c3d5e4
Verdict: approve

## Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 6 | note | Goal; Concept and documentation, 5.1 | The goal and the planned sentence for concept 5.1 say that only edited values are sent and that an outdated page does not undo other changes. There is one deliberate exception: entering a client secret also sends the unedited client ID, which replaces an ID stored in the meantime. | Client section, "Client ID: sent if it differs from the loaded value or if a client secret is entered"; the note on two users mentions it, the text for the concept does not. | Mention in concept 5.1 that the client ID is sent together with a new secret, because the two form a pair. The behavior itself is sound. |

## Previous findings

- #1: closed. A missing client ID or time zone means "keep", and an empty client ID means "cleared" (rules 1, 2, 4 and 7). The page sends an untouched empty ID as `null`, so saving only the time zone no longer touches a client stored in the meantime. `MissingClientIdKeepsAniListClient`, `MissingValuesAreKept` and `UntouchedValuesAreNotSent` cover the server, the stored rows and the page. The note on two users is corrected.
- #2: closed. The hint only shows if an ID is stored and neither the ID nor the secret is overridden; a page test covers it.
- #3: closed. Rule 3 raises neither error for an overridden field; both cases are among the builder tests.
- #4: closed. The behavior stays, as maintainer answer 1 implies, and `docs/anilist.md` tells the user to enter both values.
- #5: closed. The test host registers data protection, as `OpenIdConnectOptionsTests.CreateHost` does.

## Maintainer questions

_None._

## Checked

- **Coverage:** compared the scope and the five acceptance criteria of #29 (no comments) with the criteria table. Each has a named test, or the review for the language criterion. The out-of-scope items are stated; #30, #33 and #97 are open.
- **Premise:** read `SystemSettingsService`, its provider and registration, `SystemSettingKeys`, the options, `ApiExtensions`, `ApiPaths`, `SetupEndpoints`, `SetupRequestValidator`, `TsundokuOpenIdConnectEvents`, `SetupClient`, `SyncService`, `CollectionStore`, both `Program.cs` files and the test classes the plan extends. They behave as the plan says. `SetAsync` publishes before it returns, so the response of the `PUT` can carry the new values. `CollectionStore.ApplyChanges` takes over the time zone and notifies the pages even if no entity changed.
- **Outdated page:** went through rules 1 to 7 and the page's sending rules for a client added, removed or replaced on another device, a lost response, and a retry after a rejection. Nothing is removed unless the user clears the ID or ticks the checkbox.
- **Probe on .NET 11.0.101:** the `IConfiguration` of a built `WebApplication` is an `IConfigurationRoot`; an empty environment variable counts as an override, and a stored-only key is found in no other provider. There are 419 time zones, all with an IANA ID, including `UTC` but not `Europe/Kiev`; a lookup also accepts `W. Europe Standard Time` and `europe/berlin`. The web JSON defaults read a missing property and `null` as `null`, and an empty string as empty.
- **Not checked:** the time zone list in the built container image, because Docker was not used here. The plan states this limit as well.
- **Concept:** compared with 5.1 to 5.3, 6.2, 8.1, 9 and 10. The deviations are listed as concept changes and follow from the issue and the maintainer's answers.
- **Conventions:** feature folders are kept; no model change, no environment variable, no dependency. The page uses its own client service instead of `HttpClient` or `SyncService`, so `DataAccessConventionTests` holds. Secrets go through the encrypting service, and every key has both languages.
- **Tests:** the named tests would fail without the change. Storage, reload, rejection and overrides are covered by integration tests, which only run in CI. `TsundokuApplicationFactory` offers the captured logs and the configured settings they need. `PageTests` stays valid, because the stub answers unknown requests with 404 and the heading renders at once.
- **Simplicity:** endpoint, client and validation follow the setup wizard. `SystemSettingOverrides` is needed for maintainer answer 2.
- **Open questions:** both maintainer answers are implemented; no further decision of the maintainer is taken silently.

## Follow-up candidates

_None._
