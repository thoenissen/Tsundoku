Role: reviewer
Commit: 118bdd5309a8fdeebeeda3aa75a42408ca81b4db
Verdict: #39: findings; #75: findings

My prompt contained no intended solution, suspected cause or hoped-for verdict. The harness also passed on two messages of the maintainer ("option A everywhere", "ok"); they match `00-lead.md`.

I found no defect in the behavior of the app. The two blocking findings are missing tests: the code works, but nothing fails if it is removed. Finding numbers run across both issues and continue at 20.

## #39

### Scope
Full review of `64150100258f4105557486607048353c6de0727c..118bdd5309a8fdeebeeda3aa75a42408ca81b4db`. The checkout is the named head, and the diff is what `08-implementer.md` describes.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 20 | blocking | `src/Tsundoku.Client/Features/Sync/SyncService.cs:740`, `OnConnectivityChanged`; missing in `OutboxTests` | No test covers that a due pull follows a returning connection. I removed `_isPullDue` from the condition, and all 1461 client tests still passed. It is the only trigger in this case: a command is answered, its pull fails, and the device goes offline, which stops the timer. Without the condition nothing pulls until the next change or start: an entry deleted elsewhere stays visible, and the applied command stays on the device. The concept (9, *Results*) promises that the pull is repeated until it succeeds. `FailedPullAfterAnswerIsRepeated` and `FailedPullAfterRejectionIsRepeated` only cover the timer. | Test: load; let pulls fail; dispatch a status; report offline; let pulls work again; report online; wait until the record has left the device; exactly one request with commands was sent. I ran this test in a copy: it passes now and fails without the condition. |
| 22 | note | `src/Tsundoku.Client/Features/Scan/ScanPage.razor.cs`, `GetControls` | The plan adds the state of every unresolved scan to the lock, because the added text moves the buttons. No test notices if the state is removed again. | Extend a test of the lock: the button is locked after a listed scan changes from `Sending` to `NotSent`. |
| 23 | note | `docs/concept.md` 7.1 | The sentence "The same applies to a scan after an undo whose answer was lost" reads as if the undo were never offered there. The app does offer it if the new receipt is answered with `Applied`, which `RescanAfterWaitingUndoReceivesVolume` asserts. The behavior is safe: the undo is sent before the receipt, so a change made elsewhere leads to `Conflict`. The plan kept the sentence on purpose. | Say that the undo is then only offered if the server confirms that the volume had not been changed elsewhere. |
| 24 | note | `src/Tsundoku.Client/wwwroot/css/app.css`, `.app-notice` from 48rem on | The additional space at the end of the page only exists on phones. At 1280 x 800 in German, with many refusals and the update notice, "Ausgabe bearbeiten" and "Ausgabe löschen" stay under the notices at the end of scrolling (`desktop-de-notice-end-of-page.png`). Closing the refusals uncovers them, so nothing is lost. The script only checks phones, and there only the last button. | Also give the page this space on wide screens, or accept it knowingly. |
| 25 | note | `squad/work/durable-outbox/chromium/check.js:386`, `count()` | The script is not reliable. `count()` first asks whether the number exists and then waits up to 30 s for its text. If the number disappears in between, the scenario aborts. This happened in my first run in scenario 2, at "the command is answered"; the rest of the scenario did not run. | Read the text in one step: `Number((await status.allTextContents())[0] ?? 0)`. With it, scenarios 1 to 5 passed. |
| 26 | note | `check.js`, scenario 2, "a change whose answer was lost is sent again" | The check does not prove what it claims. The second request arrives 1 ms after the first one: Chromium itself repeats it on the dropped connection. The repetition by the outbox is not involved. | Lose every answer for 1.5 s. I did this: the outbox sent the same command again after 5.0 s, it was answered as a duplicate, and the version stayed 2. So the behavior is proved, only not by the committed script. |

### Previous findings
_N/A._ The binding findings 16 and 17 of `07-plan-reviewer.md` are implemented and tested as the handover says.

### Criteria
- Five volumes in airplane mode, closing the app, number, texts in both languages, time of the action, follow-up of #127: met and tested. Retry with backoff and results: met; finding 20 is the gap in the tests.
- Answers Q1 to Q3: implemented as recorded in `00-lead.md`.

### Follow-up candidates
_None_ besides the ones in `00-lead.md`.

## #75

### Scope
As for #39.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 21 | blocking | `src/Tsundoku.Client/Features/Sync/SyncService.cs:721`, `LoadStoredDataAsync`; missing in `OutboxCoverTests` | No test covers that a stored image is uploaded after a start with a connection. I removed the call of `UploadWaitingCoversAsync` after `Restore`, and all client tests still passed. This is the most ordinary case: choose a cover without a connection, close the app, open it again with one. Nothing else starts the upload there: no timer is running, and the connection does not change. The cover would wait until the connection is lost and returns. Every test with a restart calls `ReconnectAsync`, and scenario 3 in Chromium also restarts offline and then connects, so both use the other trigger. | Test: choose a cover while disconnected; restart; let the server answer; pull; wait until nothing is waiting, without an event of the connection; the volume has the cover. I ran this test in a copy: it passes now and fails without the call. |
| 27 | note | `CollectionStore.AcceptCover`; `SyncService.UploadCoverAsync` (`IsOnline`); `SeriesDetailPage.GetControls` (`HasWaitingCover`) | Three more rules can be removed without a failing test: an uploaded cover joins the order behind the waiting commands (otherwise these are answered with `Conflict`, and a receipt among them offers no undo); no upload timer is started while offline; the hint about a waiting cover locks the buttons of the page of a series (only the page of a volume has `HintAboutCoverLocksButtons`). | Assert the order in a case where a command and a cover of the same volume wait; choose a cover while offline and advance the time; repeat the test of the lock for the series. |

### Previous findings
_N/A._ The binding findings 15, 18 and 19 are implemented as the handover says. The tests of 15 fail if its parts are removed; I checked the form and `HasCover`.

### Criteria
- A permanent refusal is not repeated, blocks nothing, loses no other change, and is reported with title and reason: met and tested for `409`, `413` and `415`.
- The concept describes the behavior in 6.2, 9 and 10. Q4 is implemented.

### Follow-up candidates
_None_ besides the one in `00-lead.md`.

## Whole run

### Deviations
All deviations in `08-implementer.md` are justified. The removed tests have successors as listed there; I found none that was weakened without a reason in the plan.

### Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 669 file(s) need formatting.`
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`.
- `dotnet test -c Release --filter "Category!=Integration"`: server `Failed: 0, Passed: 493`; client `Failed: 0, Passed: 1461`. The client tests passed in eight further runs in a row.
- Integration tests: Docker is not available. In a copy outside the repository I ran all server tests against a local PostgreSQL 16 (CI uses 19): 818 passed, including `ReceiptUsesTimeOfAction`, `EmptyRequestIsAnswered` and `OfflineReceiptsAreAppliedAfterReconnecting`. The 12 failures need Docker itself (`ContainerImageTests` 11, `PostgreSqlContainerTests` 1).
- Changed code: in the same copy I made 30 single changes to the new code and ran the client tests for each. 22 were noticed. Of the others, six are findings 20, 21, 22 and 27. One only sets a flag for a later pull and is no defect. The last one lets `clear` in `local-store.js` keep the outbox, which no .NET test can notice; I checked it in Chromium instead (below).

### Chromium check
Chromium 159.0.8154.112, published from the reviewed commit, with the committed script.

| Scenario | Result |
|---|---|
| 1, 3, 4, 5 | All checks passed |
| 2 | Aborted by the script (finding 25). With the corrected `count()`, all its checks passed |
| Layout, phone and desktop, `en` and `de` | All checks passed |

Own additions in a copy of the script, all passed:
- A cover chosen offline, the app closed, and opened again with a connection: one upload, and the cover is assigned.
- A command answered, its pull failed, the connection lost and returned: the pull follows at once, and the command is not sent again.
- A lost answer without the repetition by the browser (finding 26).
- After signing out with a waiting change, the outbox on the device is empty, and the change is never sent. Scenario 4 only checks that the form is posted.

I looked at the screenshots of both widths and languages. Texts, number, name and navigation are complete, nothing scrolls horizontally, and the notices do not cover each other. The only remark is finding 24. The 36 screenshots are `/tmp/claude-0/s/557773406260/scratchpad/chromium-review/<phone|desktop>-<en|de>-<name>.png`.
