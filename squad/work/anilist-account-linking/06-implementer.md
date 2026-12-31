Role: implementer
Commit: 180228dbc9f73938bd85e23635806e5c18ecdfd1
Verdict: done

## #30

### Changes
| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Data`: `AppUser`, `AppUserConfiguration`, migration `20261231200947_AddAniListAccount` | Five optional AniList columns, foreign key to `cover_images`, no unique index | Two accounts, encrypted storage |
| `src/Tsundoku.Server/Features/AniList`: `AniListLinkEndpoints`, `AniListLinkService`, `AniListLinkStateProtector`, `AniListOAuthClient`, `AniListRedirectUrl`, `AniListPendingLink`, `AniListAccount`, `AniListAccessToken`, types in `Protocol` | Start, return, status and removal of a link | All three |
| `AniListClient`, `AniListQueries`, `AniListExtensions` | Viewer query with access token; registrations | Two accounts |
| `ApiPaths`, `AntiCsrfMiddleware`, `ApiExtensions` | Exemption for `GET /api/anilist/callback`; mapping | Invalid `state` (callback reachable) |
| `SystemSettingsEditor`, `AniListOptions` | Uses `AniListRedirectUrl`; new `IsConfigured` | - |
| `src/Tsundoku.Shared/Features/AniList`, `SharedResources*.resx` | Responses, outcome, query parameter; 15 keys in `en` and `de` | Texts |
| `src/Tsundoku.Client`: `ControlLock`, `CollectionPage`, `CollectionCalendar` | Lock extracted without a change of behavior; `GetDate` | - |
| `src/Tsundoku.Client`: `AniListLinkClient`, `AniListLinkSection`, `SettingsPage`, `Program`, `app.css` | Section on `/settings` | Link, show, unlink |
| `docs/concept.md` (6.2, 8.1, 10, 11), `docs/architecture.md`, `docs/anilist.md` | As planned | - |
| Comments listed in the plan, and `ApiHeaders` | Describe the new code | - |

Notes of `05-plan-reviewer.md`:

- #8: the summary of `ApiHeaders.Csrf` names the return from AniList.
- #9: after a failed unlink the confirmation stays open with the message, so the user can try again. "Cancel" closes it and removes the message (`FailedUnlinkIsReported`, `CancelRemovesFailureOfUnlink`).

### Deviations from the plan

Small and internal:

- `AniListLinkClient` reports a failure as `null` or `false` instead of a result type, because no caller distinguishes failures.
- `GET` and `DELETE /api/anilist/link` both answer `401` if the user no longer exists; the plan names it for `GET` only.
- An AniList name above 100 characters is cut, like `DisplayName` in `UserProvisioningService`.
- If the user leaves `/settings` before the server has answered the start, AniList is not opened (`LeavingPageKeepsAniListClosed`).
- The client secret and code are sent with `Accept: application/json` and a content length instead of a chunked body.

### Tests

New: `AniListLinkStateProtectorTests`, `AniListOAuthClientTests`, `AniListLinkEndpointsTests`, `AniListLinkServiceTests` (I), `AniListLinkApiTests` (I), `AniListLinkClientTests`, `AniListLinkSectionTests`. Extended: `ApiPathsTests`, `AniListClientTests`, `CollectionCalendarTests`, `SettingsPageTests` (stub for the new request; `ChangingLanguageStoresItAndReloads` selects the `PUT` request). All tests named in the plan exist; (I) needs the database.

The tests were written together with the code of each part, not run red first. To check that the lock tests are effective, `ControlLock.IsLocked` was changed to always return `false` in a copy: 39 client tests failed, among them the four double-tap tests of the section.

### Layout check in Chromium

Published client, served with the Content Security Policy of the server and a stubbed API. Scripts and screenshots: `/tmp/claude-0/s/009593771029/scratchpad/layout-implementer/` (`check.js`, `flow.js`, `shots/`).

| Combination | States | Result |
|---|---|---|
| Phone 360 px and desktop 1280 px, `de` and `en`, light | 18 each, 72 in total | no issue |
| 320, 360 and 1280 px, `de` and `en`, dark | 18 each, 108 in total | no issue |

States: not linked; API client missing; linked with avatar; linked with a name of 101 characters; linked without avatar; linked without API client; expired; confirmation; confirmation with the long name; failed unlink; failed start; outcomes `Linked`, `Denied`, `InvalidState`, `Failed`; loading; failed load; offline.

- Measured in every state, directly after the change and after 1.3 seconds: horizontal overflow, content outside the card, clipped text, overlaps, height of the buttons (44 px), size of the avatar, console errors. The rotating loading spinner was left out of the measurement.
- The locked buttons are disabled in the first measurement and enabled in the second; offline all stay disabled.
- Looked at as screenshots: phone `de` (all), phone `en` (9 of 18), desktop `de` (9 of 18), 320 px `de` dark (9 of 18). The others were only measured.
- On a phone the two German buttons are below each other, because they do not fit side by side.
- Interactions at phone and desktop width, `en`: the outcome is removed from the address and gone after a reload; a double click on "Unlink", "Cancel", the confirmation and "Link AniList account" triggers nothing unwanted; the page is usable after the back button.
- The first run reported an overflow in all phone combinations. Its cause is the version in the existing card "About Tsundoku" (see *Follow-up candidates*). The results above are from a client published with `IncludeSourceRevisionInInformationalVersion=false`.

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 487 file(s) need formatting`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --filter "Category!=Integration"`: server 325 passed, client 948 passed
- Integration tests: Docker is not available, so they did not run in the repository. In a copy outside of it, whose `PostgreSqlFixture` used a local PostgreSQL 16 instead of the container, all server tests except `ContainerImageTests` and `PostgreSqlContainerTests` passed (547). CI has to confirm them with PostgreSQL 19.
- Not checked: AniList itself. As the plan says, one real link should be made around the merge, including a denial.

### Repairs

_N/A._

### Follow-up candidates

- `/settings` overflows horizontally on phones if the version contains the commit hash (`1.0.0+<40 characters>`), because `Settings.Version` in `SettingsPage.razor` does not wrap. This happens in builds made inside a Git checkout. The Docker build excludes `.git`, so the shipped image should not be affected (not verified). It exists independently of this change.
- #74 is already recorded in `00-lead.md`: `AppUser.AniListAvatarImageId` is now a third reference to `CoverImage`.
