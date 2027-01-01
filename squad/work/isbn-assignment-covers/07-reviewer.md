Role: reviewer
Commit: 5c194602edde61c8bcc309b589338379286e1960
Verdict: #37: findings; #123: pass

## #37

### Scope
Full review of `5c19460` against `origin/main` (`git diff origin/main...HEAD`). The checkout is the named SHA, and the diff is what `06-implementer.md` describes.

### Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 18 | blocking | `IsbnAssignment.razor`, search field inside `<form @onsubmit="SubmitAsync">` | Enter in the search field assigns and receives. Input: "One Piece" volume 26 of the manga is preselected, but the book is the light novel "One Piece Novel". The user types "one piece" into "Search another series" and presses Enter (the search key of a phone keyboard). The preselected manga still matches the search, so its edition and volume stay selected and the form is submitted: the manga volume gets the ISBN of the novel and is received. Reproduced in Chromium: `CreateUnresolvedScan`, `UpdateVolume+ResolveUnresolvedScan`, `MarkVolumeReceived`. The undo restores the status but not the ISBN, and the scan is resolved. This contradicts the plan and concept 8.4: the user chooses, and the button that says what happens confirms. | Keep Enter in the search field from submitting, for example with the search outside of the form. Enter in the number field can stay. Cover it with a test; if bUnit cannot show the implicit submission of the browser, assert the structure. |
| 19 | blocking | `ReceiveResultCard` and `IsbnAssignment` after a rejected assignment | On a phone, the reason of a rejected assignment is not visible. Input: 390x740, German, tap "Zuordnen und empfangen", the server rejects `UpdateVolume` with `Deleted`. The form disappears while the request runs and returns with the answer. The browser then keeps the scroll position at the form, so "Die Änderung konnte nicht gespeichert werden." lies at 7 to 55 px, behind the app bar (56 px). The user sees the same form again with an active button and no reason. Same at 390x640 (only the last word is visible) and partly at 390x780; visible at 390x800 and above and at 1280x800. The plan wants the reason above the form, and the volume page shows its errors where they are always visible. `DuplicateIsbn` is not affected, because the shorter view of the owner replaces the form. | Show the reason where the user is looking after the tap, for example inside `IsbnAssignment` next to the button, or scroll it into view. Check it again at 390x740 and 390x640. |
| 20 | note | `IsbnAssignment.Remove`, `UnresolvedScanQueue.ResolveAsync` | If "Remove from the list" gets no answer or is rejected, for example offline, the entry silently returns to the list. A failed dismissal says so. | Set a problem for it as well. |
| 21 | note | `ScanIsbnForm` | While the ISBN is being saved, the collection already shows it, so the form says "The volume already has this ISBN." and the button "Save" disappears until the answer. On a slow connection this is visible and reads like a refusal. | Do not evaluate the state while the request runs. |
| 22 | note | `UnresolvedScanList`, view of the owner | Every entry of the list "Unresolved scans" says "The scan was added to the unresolved scans.", which only tells something directly after the scan. The dashboard already leaves this state out. | Leave it out in the list as well. |
| 23 | note | `IsbnAssignment.NoMatches` | If the looked-up series is recorded without an edition, the form says "No matching series is part of the collection." and links to "Add a series", which cannot help because the series exists. Rare, because a series is normally added with an edition. | Mention the edition in the text. |

### Previous findings
_N/A._

### Checks run
Criteria:
- German ISBN via DNB: `IsbnAssignmentApiTests.GermanVolumeIsAssignedViaDnb` with the recorded answer, `VolumeProposalsTests`, `ProposedVolumeIsAssignedAndReceived`.
- Scans created offline are resolved later: `ScanMadeOfflineIsResolvedLater`, `UnresolvedScanQueueTests`, `UnresolvedScanApiTests`.
- Scope items: list, dashboard section, dismissal and the action on the volume page are implemented and tested.
- Texts exist in `en` and `de`.

Plan: notes 13 to 17 are implemented. The listed deviations are justified; no unlisted one was found. The removed test `UnknownIsbnShowsHintAndSendsNothing` asserted replaced behavior, and `UnknownIsbnIsRecordedAndLookedUp` covers the new one.

Layout: client published from a `git archive` of the head SHA, Chromium, stubbed API. The implementer's scripts were read and run again with fresh screenshots: 25 states at 360x740 and 1280x800, in German and English, without overflow or console errors. I looked at every state at phone width in German except `searchKeepsSelection`, whose check is scripted, and at a selection in English and at desktop width.
Own additional states, without overflow:
- unlocked buttons, dark theme, 320x640
- connection lost after the lookup, invalid number, series without an edition
- rejected assignment at 390x640, 740, 780, 800, 844, 900 and 1280x800
- duplicate ISBN, a running and a rejected save on the volume page
- removal while offline, Enter in the search field

The implementer's state "rejected" takes full-page screenshots, which hide finding 19.
Files: `/tmp/claude-0/s/605710742793/scratchpad/layout-review` (`check.js`, `extra.js`, `shots`).

Not verified: a real camera, decoder and device, and the real metadata sources.

### Follow-up candidates
_None_ beyond those in `00-lead.md`.

## #123

### Scope
As for #37.

### Findings
_None._

### Previous findings
_N/A._

### Checks run
- All three criteria hold in `MetadataProviderChain` and are tested. Both tests compare the whole response, so the other fields and the source are covered.
- With the chain of `origin/main` in a copy of the tree, `LargerCoverReplacesSmallerOne` (both cases), `FailureOfLargerSourceKeepsSmallerCover` and `ProviderWithoutResultIsSkipped` fail.
- Concept 8.2 and `architecture.md` describe the new rule.

### Follow-up candidates
_None_ beyond the one in `00-lead.md`.

## Whole run

### Checks run
- `dotnet tool run reihitsu-format --check`: 0 of 640 files need formatting.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 493 passed, client 1276 passed, 0 failed.
- Integration tests: Docker is not available. In a copy outside the repository, whose `PostgreSqlFixture` uses a local PostgreSQL 16, 306 passed, 0 failed.
- Not run: `ContainerImageTests`, `PostgreSqlContainerTests`, and anything against `postgres:19`. CI runs them.

The prompt contained no intended solution or hoped-for verdict.
