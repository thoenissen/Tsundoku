Role: reviewer
Commit: b7e66d83efe4d8012c067e6e90421b6052d668e2
Verdict: pass

## #30

### Scope

Full review of `git diff origin/main...HEAD`: head `b7e66d8`, base `a03ed67` (current `origin/main`, already merged). The diff is what `06-implementer.md` describes. The merge after it brought only the changes of `main` (`.app-version`, the width of the navigation entries, their tests).

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 10 | note | `src/Tsundoku.Client/Features/Settings/AniListLinkSection.razor`, button "Unlink" of the linked state | On a phone in English, the second tap of a double tap on "Cancel" can hit "Unlink", which appears in the same place and is not locked, so the confirmation is open again. Nothing is sent, and the confirming button is locked. The approved plan leaves this button unlocked on purpose. | None needed |

No blocking findings.

### Criteria

| Criterion | Result |
|---|---|
| Two users can link two different AniList accounts | Holds. `TwoUsersLinkDifferentAccounts`, also `TwoUsersLinkSameAccount` for the maintainer's answer |
| Tokens are stored encrypted | Holds. `TokenIsStoredEncryptedAndNeverExposed` checks the column, the responses and the log |
| Invalid `state` is rejected | Holds. `InvalidStateIsRejected`, `StateOfOtherUserIsRejected`, `AniListLinkStateProtectorTests` |
| English, formatter, build, tests | Hold, see *Checks run* |
| Texts in `en` and `de` | Hold: 15 keys in both files, equal to the plan |

- **Plan:** the change does what `04-planner.md` says. The deviations are listed in `06-implementer.md` and accepted in `00-lead.md`. The notes #8 and #9 of the plan review are settled.
- **Security:** the three endpoints of the link require a user and `X-CSRF`. Only `GET` on the exact callback path is exempt. The user comes from the encrypted cookie, the redirect is always local, and `Linked` is only shown if an account is loaded.
- **Migration:** adds columns and a foreign key to `app_users`, which already has its trigger. No `ExecuteUpdate` or `ExecuteDelete`.
- **Concept and documentation:** 6.2, 8.1, 10 and 11, `docs/architecture.md` and `docs/anilist.md` agree with the code. Section 11 matches the maintainer's answer.
- **Effectiveness of tests:** three changes in a copy outside the repository, each reverted. Accepting any `state`: 3 tests failed. Removing the exemption of the callback from `X-CSRF`: 11 failed. Deleting the cookie without its attributes: 3 failed.

### Layout check in Chromium

Independent of the implementer's scripts. Client published from the reviewed commit, with the 40-character commit hash in the version, served with the server's Content Security Policy and a stubbed API. Scripts, `result.txt` and screenshots: `/tmp/claude-0/s/009593771029/scratchpad/layout-reviewer/` (`check.js`, `flow.js`, `shots/`, `sheet-*.png`).

| Combination | States | Result |
|---|---|---|
| Phone 360 x 740, `en` and `de`, light | 19 each | no issue |
| Desktop 1280 x 900, `en` and `de`, light | 19 each | no issue |
| Narrow phone 320 x 640, `en` and `de`, dark | 19 each | no issue |
| Desktop 1280 x 900, `en` and `de`, dark | 19 each | no issue |

152 checks in total. States: not linked; API client missing; linked; linked with a name of 100 characters; linked without avatar; linked without API client; expired; confirmation; confirmation with the long name; failed unlink; failed start; outcomes `Linked`, `Denied`, `InvalidState`, `Failed`; failed load; loading; connection lost while linked; offline from the start with an outcome.

- Measured directly after the change and 1.3 seconds later: horizontal scrolling, content outside the card, clipped text, overlaps, button height, avatar size and loading, clipped navigation labels, console errors, and that the outcome is removed from the address.
- The buttons that send a request are disabled in the first measurement and enabled in the second. While offline, all stay disabled.
- Looked at as screenshots: phone `en` and `de` light (all 19 states each), desktop `de` light and `en` dark (all 19 each), narrow `de` dark (10 of 19). The other combinations were only measured.
- Interactions at 360 and 1280 px in `en` and `de`: a double click on "Unlink" or "Cancel" sends nothing, on the confirming "Unlink" one `DELETE` and no `POST`, on "Link AniList account" one `POST`, and AniList is opened once. After the back button the section is usable. The outcome is visible without scrolling and gone after a reload.

### Previous findings

_N/A._

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 488 file(s) need formatting`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 325 passed, client 950 passed, 0 failed
- Docker is not available, so the integration tests did not run in the repository. In a copy outside of it, whose `PostgreSqlFixture` used a local PostgreSQL instead of the container, all server tests except `ContainerImageTests` and `PostgreSqlContainerTests` passed (547). CI has to confirm them with PostgreSQL 19.
- Not checked: AniList itself. As the plan says, one real link should be made around the merge, including a denial.

### Follow-up candidates

- #74, already recorded in `00-lead.md`: still valid. `AppUser.AniListAvatarImageId` is a third reference to `CoverImage`, which the cleanup must regard.
- The overflow of `/settings` on phones caused by the commit hash in the version, recorded in `00-lead.md`, is already fixed by the merged `main` (`.app-version`). At 320 and 360 px it no longer occurs, so no issue is needed.
