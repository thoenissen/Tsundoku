Role: implementer
Commit: 63ae20f7106ea8cf18abbc744c37dd1717943cae
Verdict: done

## #29

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Shared/Features/Settings/*` (new) | Response without secrets, request, field and error enums, error response | Secrets are never sent back |
| `src/Tsundoku.Server/Features/Settings/*` (new) | `SystemSettingsEndpoints` (`GET`/`PUT /api/settings/system`), `SystemSettingsEditor`, `SystemSettingsChangeBuilder` (rules 1 to 7), `TimeZoneCatalog`, `SettingsExtensions` | Effect without restart; secrets; IANA list |
| `src/Tsundoku.Server/Infrastructure/Settings/SystemSettingOverrides.cs` (new) | Finds settings fixed by another configuration source | Maintainer answer 2 |
| `src/Tsundoku.Server/Infrastructure/Settings/GeneralOptions.cs`, `.../Authentication/TsundokuOpenIdConnectEvents.cs` | `TryGetPublicOrigin` moved, logic unchanged | Callback URL |
| `src/Tsundoku.Server/Infrastructure/Api/ApiPaths.cs`, `ApiExtensions.cs`, `Program.cs` | `AniListCallback`, mapping, registration | Callback URL |
| `src/Tsundoku.Client/Features/Settings/SystemSettingsClient.cs`, `SystemSettingsResult.cs`, `SystemSettingsResultStatus.cs` (new) | Loads and saves; pulls if the time zone differs from the one in the store | Effect without restart |
| `src/Tsundoku.Client/Features/Settings/SystemSettingsPage.razor`, `.razor.cs` | Page instead of the placeholder | Scope; maintainer answers 1 and 2 |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `.de.resx` | The 19 keys of the plan with its texts | `en` and `de` |
| `docs/anilist.md` (new), `docs/concept.md`, `docs/architecture.md`, `docs/operations.md`, `README.md` | As planned. Concept 5.1 names the exception of note 6 in `05-plan-reviewer.md`: a new client secret is sent with the displayed, unedited client ID and replaces an ID stored in the meantime | Documentation |

### Deviations from the plan

- `SystemSettingsClient` also treats a timeout (`OperationCanceledException`) as `Failed`, as `AniListSearchClient` does; `SetupClient` does not.
- `TimeZoneCatalog.GetIds` does not add a blank current value, so a time zone overridden with an empty value gives no empty entry.
- While a request is in progress the whole form is disabled, not only the button, as in `AddSeriesPage`. The answer refills the fields and would otherwise overwrite input.
- No CSS was needed. In a first version the browser check showed 28 px below the card headings instead of the 12 px of `/settings`; the markup now keeps the heading outside the `form` stack.

### Tests

- Server, new: `SystemSettingsChangeBuilderTests`, `SystemSettingsEditorTests`, `TimeZoneCatalogTests`, `SystemSettingOverridesTests`; with `Category=Integration`: `SystemSettingsApiTests` with every case the plan names.
- Client, new: `SystemSettingsClientTests`, `SystemSettingsPageTests` (helper `SystemSettingsTestData`), `SharedResourcesTests.EverySystemSettingsErrorHasText`. Changed: `ClientTestContext` registers `SystemSettingsClient`.
- The tests were written together with the code, not run against a tree without it. No existing test was changed.

### Browser check

Script: `/tmp/claude-0/s/201615350304/scratchpad/layout/check.js`; screenshots: `/tmp/claude-0/s/201615350304/scratchpad/layout/shots` (`<size>-<language>-<state>.png`).

To repeat it: `dotnet publish src/Tsundoku.Client -c Release -o /tmp/claude-0/s/201615350304/scratchpad/layout/site`, then `node /tmp/claude-0/s/201615350304/scratchpad/layout/check.js [<site>/wwwroot] [<output directory>]`. The script serves the published client with a stubbed API and exits with 1 on a problem.

- Sizes 320x640, 390x844 and 1280x900, each in `en` and `de`.
- States: empty, stored secrets, saved, rejected, offline, all four settings overridden, load failure with retry, and dark theme with stored secrets. The redirect URL is 92 characters long, the list has every time zone Node knows.
- Checked by script: no sideways scrolling, nothing outside the viewport or its card, headings and error text per language, sent bodies, cleared secrets, kept input, disabled controls, no page or console errors. Measured: 16 px between cards and fields, 12 px below headings, controls 44 px high.
- Result: 156 checks, 0 problems. The long URL wraps within its box on phones and fits on one line on the desktop.
- Looked at by eye on the final markup: `desktop-de-stored`, `phone-en-saved`, `phone-de-dark`, `phone-de-load-failed`; before the spacing fix: `phone-de-stored`, `phone-de-overridden`, `phone-en-offline`, `desktop-en-error`. The other screenshots were only checked by the script. In full-page screenshots the fixed bottom navigation covers the middle of the page; that is an effect of the capture.
- Not checked: other browsers, real devices, and the page against the real server.

### Follow-up candidates

- Disabled text inputs look like editable ones: `.form__field input` in `wwwroot/css/app.css` sets text and background color, which replaces the browser's dimming, and there is no rule for `:disabled`. Only the `select`, checkbox and buttons look disabled. Visible on this page for overridden settings (`phone-de-overridden.png`), where the hint below the field explains it, and on every form that is disabled while offline or busy, for example `/series/new`. A shared rule would change all pages, so it was left out.

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --force -- <changed .cs files>`: 0 of 31 files formatted in the last run; `--check`: "0 of 458 file(s) need formatting."
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 277 passed, client 898 passed, 0 failed, 0 skipped.
- Docker is not available, so the integration tests did not run in the repository. As a substitute, a copy of the tree outside the repository, with only `PostgreSqlFixture` changed to a local PostgreSQL 16 (the fixture uses 19), ran the server tests without `Deployment` and `PostgreSqlContainerTests`: 482 passed, 0 failed, including `SystemSettingsApiTests`. That run was before the last markup change of the page; the server code is unchanged since. The copy and the database are removed. CI has to confirm the result with PostgreSQL 19.

### Repairs

_N/A._
