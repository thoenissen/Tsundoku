Role: reviewer
Commit: 62e38632f624982ccfca1306b63f5d905b50d9db
Verdict: pass

## #29

### Scope

Head `62e38632f624982ccfca1306b63f5d905b50d9db`, base `origin/main`; full review. The commits after `63ae20f` (the implementer's commit) only change `squad/work/`.

### Findings

No blocking finding.

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | note | `src/Tsundoku.Client/Features/Settings/SystemSettingsPage.razor` | The hints below the fields are not linked to their controls, so a screen reader does not announce on focus that a secret is stored or that clearing the client ID removes both values. The other text fields of the app have the same gap; only the two cover uploads use `aria-describedby`. | Link the hints with `aria-describedby`, here or for all forms at once. |
| 2 | note | `docs/concept.md`, 6.2 | The new sentence about the settings page stands between `SystemSetting` and "It does not derive from the common base entity", so "It" now reads as the page or its endpoint. | Move the new sentence to the end of the paragraph, or write "`SystemSetting` does not derive". |
| 3 | note | `SystemSettingsPage.razor`, `#system-settings-saved` | The success text keeps the default paragraph margin, so its distance to the button is larger than that of the error text (seen in `phone-de-saved.png` and `phone-de-rejected.png`). | Optional: remove the margin. |

### Criteria

- **Effect without restart:** holds. `SetAsync` publishes before the `PUT` answers; `SavedSettingsTakeEffectWithoutRestart` checks the options, a new `GET` and the change feed. The client pulls a changed time zone (`ChangedTimeZoneIsPulled`; also seen in the browser as one additional pull).
- **Secrets never returned:** holds. The response type has only flags, the error only an enum value. `SecretsAreNeverReturned` checks the bodies, the logs and the stored rows. Both endpoints require the sign-in and the anti-CSRF header, each with a test.
- **English, formatting, warnings, tests, `en` and `de`:** hold. All 19 keys exist in both languages.
- **Scope of the issue:** the redirect URL, both AniList values, the API key, the IANA list and `docs/anilist.md` are there. The button label and "applications cannot be deleted" agree with the AniList API documentation.
- **Maintainer answers 1 and 2:** implemented as recorded in `00-lead.md`.
- **Plan:** rules 1 to 7 and the sending rules of the page are implemented. The listed deviations are justified; no unlisted one was found.

### Layout check

Own script and own publish of the reviewed tree: `/tmp/claude-0/s/201615350304/scratchpad/layout-review/review.js`, screenshots in `shots` next to it.

- 390x844 and 1280x900, each in `de` and `en`, with a stubbed API and a redirect URL of 85 characters. States: empty, stored, end of the page, rejected, saving, saved, save failed, offline, all overridden, only the secret overridden, load failed. 68 checks, 0 failed: overflow, save button not covered by the bottom navigation, sent bodies and CSRF header, kept input, pull after a changed time zone, locked form while offline.
- Looked at, phone: every state, each in at least one language; overridden, rejected, save failed and offline partly in both. Desktop: stored, rejected, offline and overridden in `de`; saved, overridden and only the secret overridden in `en`. The other screenshots were only checked by the script.
- Result: cards, fields and hints are aligned, the long URL wraps inside its box on the phone, no text is cut off on the page. Locked text fields look like editable ones (see *Follow-up candidates*); the hint below them explains the lock. The cut-off label in the German bottom navigation is the subject of #104.
- The implementer's script asserts what `06-implementer.md` says. It was read, not run again.

### Follow-up candidates

- Disabled text inputs look like editable ones. `.form__field input` in `src/Tsundoku.Client/wwwroot/css/app.css` sets the text and background color and there is no `:disabled` rule, so only the `select`, checkboxes and buttons are dimmed. Confirmed in `phone-de-overridden.png`, `desktop-en-overridden.png` and `phone-de-offline.png`. The CSS is not part of this change, and the rule affects every form that is disabled while offline or busy.
- Finding 1, if it is solved for all forms.

## Whole run

### Previous findings

_N/A._

### Checks run

- `dotnet tool run reihitsu-format --check`: "0 of 458 file(s) need formatting."
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 277 passed, client 898 passed; 0 failed, 0 skipped.
- Docker is not available, so the integration tests did not run in the repository. Substitute: a copy of the tree outside the repository, with `PostgreSqlFixture` pointing to a local PostgreSQL 16 instead of 19, ran the server tests matching `SystemSetting`, `Authentication` or `Setup`: 158 passed, 1 failed. The failure is `ContainerImageTests.EmptyDatabaseStartsSetupMode`, which needs Docker. All 9 `SystemSettingsApiTests` passed. The other integration tests did not run; CI has to confirm them.
- Effectiveness of the tests: nine deliberate faults in that copy, one at a time, each made at least one new test fail: no pull after saving, client ID always sent, cleared ID sent as missing, secret field not cleared, removal hint despite an overridden secret, time zone lookup instead of the list, cleared ID keeping the secret, changes not stored, overrides not reported.
- The copy and the local database are removed.
