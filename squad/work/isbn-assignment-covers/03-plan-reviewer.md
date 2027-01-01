Role: plan-reviewer
Commit: 94c0290
Verdict: #37: revise; #123: approve

## #37

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | blocking | Approach: `IsbnAssignment`, `UnresolvedScanList`; Localization: `Scan.UnknownReceiveHint` | The warning of maintainer answer 1 is missing exactly where it matters most. The hint "not sent, lost on reload" and "Try again" are only in `UnresolvedScanList`, and the list leaves out the ISBN that is open. A book scanned offline is the open one, so the user sees only `Common.OnlineOnly` and a card saying that the scan was added to the unresolved scans. A user who scans one book offline and closes the app loses it after being told it was kept. The same card stays if the server rejects the scan and the queue drops it. | `02-planner.md`, `UnresolvedScanList` ("The ISBN open in `IsbnAssignment` is left out"), "Offline it shows `Common.OnlineOnly`", and the new meaning of `Scan.UnknownReceiveHint`. `ScanSession.Receive` makes every unknown ISBN the `LastResult`. The planned test "an unsent entry says that it can be lost" passes with the entry in the list alone. | Show the state of the scan (sent, not sent with the hint and "Try again", rejected) also for the open ISBN, and let the text of the card depend on it. Test it directly after an offline scan, without a second scan. |
| 2 | blocking | Approach: `IsbnAssignment` | The open scan cannot be dismissed. The form only offers to remove the scan if a volume has the ISBN and is received; "Dismiss" is only in the list, which leaves the open ISBN out. `LastResult` survives leaving the page, so a book scanned by mistake stays without a dismiss action until another book is scanned or the mode is switched. The same happens after "Assign" in the list, which also has no way back. The scope asks for "resolve or dismiss", and the maintainer chose to store every unknown ISBN knowing that mistakes have to be dismissed. | `02-planner.md`, `IsbnAssignment` and `UnresolvedScanList`; `ScanSession.LastResult` is only replaced by a scan or removed by `SwitchMode` or `Undo`; `ScanPageTests.SessionIsKeptWhenPageIsLeft` | Offer "Dismiss" for the open scan as well, or keep it in the list. Test dismissing directly after the scan. |
| 3 | blocking | Approach: `VolumeAssigner` step 4, `ScanSession.ReceiveAssigned`; Concept 7.1 | The plan does not say what happens if the chosen volume is already `Received` but has no ISBN, and nothing tests it. This is a normal case: volumes recorded by hand get their ISBN by scanning. The form offers such volumes ("volumes of the edition without ISBN"). "Creates the same receipt as a scan" would list a receipt that did not happen, and the planned sentence for concept 7.1 ("also receives the volume, with the time of the confirmation") contradicts the rule there that setting `Received` again keeps `ReceivedAt`. | `concept.md` 7.1 ("setting `Received` again keeps it") and 8.4 ("already received: a notice ...; nothing is changed"); `ScanSession.Receive` creates no receipt in this case, while `CreateReceipt` called directly returns one with `PreviousStatus = Received` and no `ReceivedVersion` | State that only the ISBN is assigned and the scan resolved, with the outcome `AlreadyReceived`, no receipt, and a button text that fits. Reusing the decision in `Receive` would cover it. Limit the sentence in 7.1 to volumes that are not received. Add a test. |
| 4 | blocking | Approach: `VolumeProposals`, selects of `IsbnAssignment` | Several series with the same rank are not handled. The collection holds manga and light novels, and an adaptation usually has the same title as its novel, so both are rank "equal", often with the same publisher, language and volume number. The plan gives no rule for the series in this case, so an arbitrary one is preselected, and one tap assigns and receives it. The select does not say that it shows the type, so "title – German edition" appears twice. This endangers "assigned to the correct volume". Rank 2 is preselected too, although it also matches other series: "Naruto" is contained in "Boruto: Naruto Next Generations". | `SeriesDto.Type` has `Manga` and `LightNovel`; only `AniListMediaId` is unique for a series (`SeriesConfiguration`); `IsbnMetadataResponse` has no type; `VolumeProposalsTests` lists no case with two equal matches; `OrderVolumePicker` shows title and edition name only | Preselect only if the best match is unambiguous, otherwise only list the candidates. Show the type where titles can be equal. Decide whether rank 2 may preselect. Add tests for manga and novel with the same title, and for a spin-off. |
| 5 | note | Approach: volume page, `ScanSession.Receive` | An open scan stays open if its book is received another way: the ISBN is entered on the page of the volume and the book is scanned again. It then stays on `/scan` and on the dashboard until somebody opens it and removes it. The plan also does not say that "receive it" for a volume that already has the ISBN resolves the scan. | `02-planner.md`, "It does not resolve an open scan of this ISBN"; only `VolumeAssigner` sends `ResolveUnresolvedScan` | Resolve the open scans of an ISBN whenever a volume with it is received in Receive, and say so for the "receive" button. |
| 6 | note | Approach: `VolumeAssigner`, `UnresolvedScanQueue` | Two states are unclear. (a) The assigner sends the unsent create command, but nothing says that the queue then drops it. Until the next retry, the resolved ISBN would appear as unsent, because `UnresolvedScanOverview` merges both. (b) The unanswered commands have to be kept per ISBN and shown when the entry is opened again, because another book can be scanned or the page left meanwhile. If the store shows after an unanswered assignment that the volume has the ISBN, both "Try again" and "only offers to receive it" apply. | `02-planner.md`, `VolumeAssigner` steps 2 and 3; `CommandDispatcher` pulls also after a missing answer | Name the owner of both states and which of the two views wins. Let `ScanMadeOfflineIsResolvedLater` assert that the entry is gone. |
| 7 | note | Approach: `ScanPage` | `/scan?isbn=…` can be opened before the collection is loaded, for example after a reload. "If it still exists" then finds nothing. | `ScanPage` shows a loading indicator until `Store.IsLoaded` | Evaluate the parameter once, after the load. Add this case to the test. |
| 8 | note | Concept and documentation | The list is only shown in Receive, while the row of `/scan` in concept 10 names it for the whole page and lists only the receipts as an addition of Receive. 8.4 supports the plan, so this is a clarification, but it is not among the concept changes. | `concept.md` 10, row `/scan` | Name it explicitly in the change of that row. |
| 9 | note | Tests | `ProjectionMatchesServerForUnresolvedScans` compares whole DTOs, but PostgreSQL stores microseconds and .NET has ticks of 100 ns. With the current time as `ScannedAt`, projection and server usually differ. | `ClientSynchronizationTests` compares DTOs with `Assert.Equal` and uses `WithoutTime` for `ReceivedAt` | Use a value without a fraction in `SyncCommandFactory`, or truncate `ScannedAt` when the command is built. |

### Previous findings

_N/A._

### Maintainer questions

_None._ The concept and the maintainer's answers decide findings 1 to 4.

### Checked

- Coverage: both criteria and all four scope items have an approach and a named test; "dismiss" has the gap of finding 2. `ProposedVolumeIsAssignedAndReceived` and the integration test assert the criterion.
- Premise: #33 and #35 are closed. Read `ScanSession`, `ScanPage`, `ReceiveResultCard`, `CommandDispatcher`, `SyncService`, `CollectionStore`, `CommandProjection`, `SyncCommandExecutor`, `VolumeCommandHandler`, `VolumeReadOverrideCommandHandler`, `VolumeDetailPage`, `DashboardPage`, `ConnectivityService` and the metadata endpoints. The named types and behavior exist; a repeated create command is answered with `Duplicate` before `AlreadyExists`; `AppUser` is part of the feed.
- Atomicity: a rejected volume command leaves the scan open for a new volume (`NotFound`) and for an existing one (`IsbnMismatch`).
- Concept: compared with 6.1, 6.2, 7.1, 8.2, 8.4, 9 and 10. The changes that follow the maintainer's answers are listed; findings 3 and 8 remain.
- Conventions: feature folder, writing only through commands, `EntityBase`, migration with trigger, soft delete, no setting, both languages. No violation.
- Tests: the recorded DNB answer gives "One piece", 26, "Carlsen Manga!", so the integration test fits. `Tsundoku.Server.Tests` can use client types through the reference to the server project.
- Simplicity: no smaller design found that keeps the maintainer's four answers.
- Open questions: compared the four answers in `00-lead.md` with the plan; answer 1 is not fully implemented (finding 1).

### Follow-up candidates

_None._

## #123

### Findings

| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 10 | note | Tests | The list of tests that assert replaced behavior is incomplete. `ProviderWithoutResultIsSkipped` fails as well: its second lookup finds Google Books first and now also asks Open Library, so `Assert.Single(...)` finds two requests. | Built the planned chain in a throwaway copy and ran the metadata tests without Docker: 124 passed, 3 failed (`LaterProvidersAreNotAsked`, `MissingCoverIsTakenFromLaterProvider` for Google Books, `ProviderWithoutResultIsSkipped`) | Name the test and the new expectation. The checks of source and failures stay. |
| 11 | note | Notes | The chain falls back to the small cover only if the lookup at Open Library fails. If the lookup succeeds and the download of the image fails, the address of Google Books is already replaced, so showing answers `502` and the volume is created without a cover. Before the change it got the small one. The plan saw many dropped connections at Open Library. | `MetadataEndpoints.GetCoverAsync` and `StoreCoverAsync` only know the one `CoverImageUrl` and answer `502` for a `CoverImageException` | Name it as an accepted risk in the plan, or as a follow-up candidate. |
| 12 | note | Approach: `MetadataProviderChain.FindAsync` | Ending the chain early with a large cover has no effect at present, because Open Library is the last provider, and no test can cover it with the real registrations. | Order in `MetadataExtensions` | Leave it out unless it makes the failure rule simpler. |

### Previous findings

_N/A._

### Maintainer questions

_None._ The issue leaves the choice between the two ways to the implementation.

### Checked

- Coverage: every criterion has a test. `LargerCoverReplacesSmallerOne` fails on the current code, which returns the first cover (`MetadataProviderChain.FindAsync`).
- Premise: #119 and #120 are closed. `OpenLibraryMetadataProvider` reads `"covers": null` as no cover, as stated. The measurement was not repeated.
- Failure rule: compared the planned rule with the existing chain tests for every order of failure and result. Only a small cover after a failure of Open Library changes, as described.
- Concept: 8.2 is the only section with the rule, and the plan changes both places there.
- Conventions: no migration, setting or text is needed.

### Follow-up candidates

_None._

## Whole run

- The prompt contained no intended solution or hoped-for verdict.
- No file was changed except this handover. The copy for finding 10 was in a temporary directory and is deleted.
