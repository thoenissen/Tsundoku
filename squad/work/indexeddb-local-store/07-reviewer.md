Role: reviewer
Commit: f5102fd
Verdict: findings

## Scope
Full review of `f5102fd21093b6fa07ea2765904d1c34a61fc766` against `origin/main` `07c5a9572c9c28c72254a2258b096404d4fd692c`. The checkout and the diff match `06-implementer.md`. The prompt contained no intended solution and no hoped-for verdict.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 9 | blocking | `src/Tsundoku.Client/Features/Account/SignOutForm.razor.cs`, `SignOutAsync` | The sign-out button stops working if the page is not left after `form.submit()`. Input: online, tap *Sign out*, the server answers slowly, press Stop (or Esc) in the browser, tap *Sign out* again. Nothing happens and no message appears, until the page is reloaded. The user stays signed in although the device was already cleared. `_isSigningOut` is only reset after a `JSException`, but `submitForm` returns without an error as soon as the navigation has started. The comment on the field ("the page is left afterwards, so this is only reset if that failed") is therefore wrong. This is rare, but a regression. Measured in Chromium with the published clients: after Stop and a second click, the server received 1 `POST` from this head (still on `/settings`) and 2 from the base commit (signed out). | Reset `_isSigningOut` in a `finally` after the call of `SubmitFunction`; the guard is only needed while the data is being removed. Tried in a scratch copy: the same check then signs out, and the existing `SignOutFormTests` pass. Add a test that submits again after a successful call of `SubmitFunction` and expects a second call, and correct the comment on the field. |
| 10 | note | `docs/architecture.md`, end of *Local store* | The paragraph "A new command type needs an entry on `SyncCommand` ..." now ends the new section *Local store*, to which it does not belong. | Insert *Local store* after this paragraph. |

## Previous findings
_N/A._ Note 8 of `05-plan-reviewer.md` is implemented: after Back, the page restored from the back/forward cache loads itself again, after a successful and after a failed sign-out.

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 649 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 493 passed, client 1335 passed, 0 failed
- **Integration tests:** Docker is not available, so they did not run in the repository. In a scratch clone with a local PostgreSQL 16 and a role without superuser rights, 342 of 345 tests of the filter (names containing `Features.Sync`, `Features.Progress`, `Features.Orders` or `Data`) passed. The three failures are `ContainerImageTests`, which need Docker. The other integration tests and PostgreSQL 19 are left to CI.
- **Effectiveness of the server tests** (scratch clone): with `ReadCommitted`, `FeedReadsOneSnapshot` fails; without the comparison of the database, three cases of `CursorOfOtherDatabaseReturnsCollection` fail; without the comparison of the position, `CursorAheadOfSequenceReturnsCollection` fails.
- **Effectiveness of the client tests**, which `06-implementer.md` left open (scratch clone): 17 single changes that break the production code were each caught by at least one test. They cover loading and saving in `SyncService`, replacing in `CollectionStore`, flag, order and format in `LocalStore`, storing and falling back in `AccountService`, all steps and guards of `SignOutForm`, and a missing object store.

### Chromium check
Own `dotnet publish` of the head and of the base commit from fresh clones. `check.js` of the implementer: 76 passed, 0 failed.

- **Does the script prove its steps?** Yes, for what each step claims. It reads IndexedDB directly and compares it with the data of the stub, holds the answer back in step 2, stops the server in addition to the offline mode in step 3, and confirms `persisted: true` in step 5.
- **Gaps of the script,** closed with an own script, all passed:
  - App *started* offline, German at 390 px and English at 1280 px, on ten pages including both settings pages, scan, new order and add series: every sign-out button is disabled, no unhandled error, nothing wider than the page.
  - Pull answered after the clearing while the page is still open: the device stays empty. A later pull of a second tab stores nothing either.
  - Server answers `500`, or `200` with HTML: the stored collection is shown.
  - Without IndexedDB the app loads the collection and signs out.
- **Not covered by the script:** a sign-out whose navigation is stopped, see #9.
- **Screenshots** of the app bar and the settings page at 390 and 1280 px, German and English, online and offline: correct. Offline, the icon and the button are visibly greyed out, the notice is above the button and wraps cleanly, and nothing overlaps or is cut off. Online, the script finds the app bar and the account section identical to the base commit.

Files: `/tmp/claude-0/s/233473451127/scratchpad/review-r1/` (`check.log`, `probe.js`, `stop.js`, `mut.py`, `out/`, `outprobe/`).

### Criteria
| Criterion | Result |
|---|---|
| Collection fully visible after an offline reload | Met; tests and Chromium steps 1 to 3 |
| Logout removes all local data | Met; tests and Chromium step 5. #9 concerns repeating a stopped sign-out. |
| Restored server is detected (comment on #38) | Met; integration tests on PostgreSQL 16 and Chromium step 4 |
| English only; formatter, build, tests | Met |
| New UI texts in `en` and `de` | No new text; the existing texts appear in both languages |

The deviations listed in `06-implementer.md` are justified, and no unlisted one was found.

## Follow-up candidates
_None._
