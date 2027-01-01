Role: plan-reviewer
Commit: 4b876a888f6b176e7f17b3769af16dd71e277c7d
Verdict: #125: approve; #126: approve

Reviewed plan: `02-planner.md`. No blocking findings. Findings 1 and 5 are needed to build and to run the layout check, so the implementer should read them first.

## #125

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Approach, `Volumes/VolumeCommands.cs` | The plan makes `releaseDate` a parameter of `AssignIsbn` but names only the integration test as a caller to adapt. A production caller exists as well, and the build breaks without it. | `src/Tsundoku.Client/Features/Volumes/VolumeDetailPage.razor:103`: `VolumeCommands.AssignIsbn(Volume, isbn)` | Pass `null` there, which keeps its behavior as *Out of scope* demands. |
| 2 | note | Approach, decision "Repetition" | `RetryAsync` sends the stored `UpdateVolume` again. A release date that the volume got between the lost answer and "Try again", and that the store already shows, is replaced by the looked-up one if the first request was never applied. The cover has no such gap, because `SendAsync` reads the store before `SetVolumeCover`. | `VolumeAssigner.RetryAsync` and `UnresolvedScanAssignment.Commands` keep the same instances; `VolumeCommandHandler.UpdateAsync` overwrites every value. Today the same path overwrites the date with the old `null`, and number, label and price likewise, so it is no regression. | Accept it: a new command would lose the idempotency. Name it in the handover and among the review notes of the pull request, because the accepted race is described as "a change of another device no pull has delivered yet", which this is not. |
| 3 | note | Approach, `VolumeAssigner.cs`, step 3 | The volume read again can have another ISBN by now. The command then overwrites an ISBN the client knows about, although the form only offers volumes without one. Storing the cover makes this window much longer than today. | `IsbnAssignment.Volumes` filters `Isbn == null`; step 3 only looks at the other values | Decide it consciously. Last write wins (concept 9) with the conflict logged is defensible; say so in the comment at step 3. |
| 4 | note | Approach, decision "Own request for `SetVolumeCover`" | The plan stores the cover before the assignment so that closing the app leaves the scan open. Its own request between the assignment and `ReceiveAssigned` opens a smaller window of the same kind: ISBN assigned, scan resolved, volume not received. | `SendAsync` order in the plan; `UpdateVolume ResolveUnresolvedScan` is already applied at that point | The reasons for the separate request and for `EndAssignment` after the cover hold (a rejected `UpdateVolume` does not stop later commands, see `SyncCommandExecutor.ExecuteAsync`). Mention the window in `docs/architecture.md` next to the reason for the order. |
| 5 | note | Whole run, layout check | (a) The stub of `metadata/isbn/{isbn}` must contain `fallbackCoverImageUrl`, also if it is `null`. Otherwise `MetadataClient.LookupAsync` gets a `JsonException` for the `required` property and the form shows "The lookup failed." (b) The state with the most text is missing: `NumberHasOtherIsbn` together with the new hint, when the looked-up number belongs to a volume with another ISBN and the user selects a different volume. | (a) `MetadataClient.LookupAsync`, `catch (JsonException)`. (b) `IsbnAssignment.razor` shows `HasOtherIsbn` independently of the selected volume | Add the state to the list. Put the new hint above `NumberHasOtherIsbn`: directly after "Volume 26 already has another ISBN.", "The volume also gets this cover." reads as if it meant volume 26. |
| 6 | note | Concept and documentation, 7.1 | The same item says what undoing the receipt keeps: "the ISBN and a volume created by the assignment". The added cover and release date stay as well. | `docs/concept.md`, 7.1, last item; `VolumeCommands.UndoReceipt` only changes the status | Add the added values to that sentence. |

### Previous findings
_N/A._

### Maintainer questions
_None._ How the values are taken over is answered (Q1, option A), and the plan follows the answer.

### Checked
- Coverage: each criterion maps to a named test. `GapsOfVolumeAreFilled`, `IncompleteReleaseDateIsNotTakenOver`, `FailedCoverStillAssignsIsbn` and `ChangedOfferLocksButtons` cannot pass on today's code, which has no hint, sends no `PUT` for an existing volume and does not include an offer in `GetLayout()`.
- Premise: read `VolumeAssigner`, `UnresolvedScanQueue`, `UnresolvedScanAssignment`, `UnresolvedScanOverview`, `ScanSession`, `IsbnAssignment`, `CommandDispatcher`, `CommandProjection`, `VolumeCommandHandler`, `SyncCommandExecutor`. `UpdateVolume` carries the release date on the client and the server, and `SetVolumeCover` is applied independently of a rejected earlier command of the request.
- Running state: while `SetVolumeCover` is sent, `IsAssigning` stays true, so `IsbnAssignment.View` is `Pending`, and `ScanSession.Receive` and `UnresolvedScanQueue.ResolveAsync` change nothing, as the plan says.
- Version: `DispatchAsync` pulls before it returns, so `SetCover` and `MarkReceived` use the version after the previous command.
- Fixture: `_volume` has neither a cover nor a release date, and the stubbed lookup has a cover and only a year, as the plan says. The listed existing tests exist.
- Concept: 7.1, 8.2, 8.4 and 10 (`/scan`) contain the quoted rules; the changes are listed. 8.2 changes as the issue asks.
- Conventions: writes only through commands, no model change, no setting, texts in both languages and confirmed by the maintainer.
- Simplicity: no smaller way found that keeps a rejected assignment from changing the cover.
- Dependency #37 is closed; the issue has no comments.

### Follow-up candidates
_None._

## #126

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 7 | note | Tests | Every test of the new endpoint behavior is an integration test, so nothing proves `UseCoverAsync` before CI. Only the chain test runs here. | `MetadataCoverApiTests` has `Category=Integration`; `MetadataEndpointsTests` runs without a database, but covers only requests rejected before the cache is read | Acceptable, because the lookup reads the database cache. State in the handover and the pull request that these tests did not run locally, unless the PostgreSQL 16 binaries the plan names work. |
| 8 | note | Approach, `MetadataEndpoints.cs`, `MetadataProviderChain.cs` | The documentation comments that describe the old rule are not listed. | `<returns>` of `GetCoverAsync` and `StoreCoverAsync` ("if the source does not provide a valid image"); `<returns>` of `MetadataProviderChain.FindAsync` | Update them with the change. |

### Previous findings
_N/A._

### Maintainer questions
_None._ The handling of entries cached before the change is internal and is decided with a reason.

### Checked
- Coverage: each criterion maps to a named test. `LargerCoverReplacesSmallerOne` compares the whole record and fails without the change; `SmallerCoverReplacesUnavailableOne` gets 502 today.
- Premise, chain: a cover is only replaced by the one of Open Library, so at most one fallback exists. `OnlyCoverIsKept`, `FailureOfLargerSourceKeepsSmallerCover` and `FailureWhileLookingForCoverKeepsResult` compare whole records, as the plan says.
- Premise, endpoints: both end in the same `try`/`catch (CoverImageException)`. `CoverImageDownloader` turns bad status codes, connection failures, timeouts, refused redirects and oversized images into this exception, and its `ReadImageAsync` validates the image. `StoreFromUrlAsync` downloads before it touches the context, so a second attempt starts clean.
- Premise, cache: `MetadataCache.FindAsync` reads with `JsonSerializerOptions.Web` and treats a `JsonException` as not cached; `src` contains no `WhenWritingNull`. An entry without the `required` property therefore counts as not cached. `docs/architecture.md` states this rule.
- Creations of `IsbnMetadataResponse`: four in the providers and three in the client tests, as the plan lists.
- Tests are possible: `FakeCoverServer` has `RespondStatus`, `FailConnection`, `Respond` and `Requests`; `GoogleBooksHandwrittenAnswer` has the ISBN of `MetadataCoverApiTests` and a thumbnail.
- Time: provider timeout 10 s, download timeout 30 s including redirects, so at most about 90 s, as the plan says.
- Security: both addresses come from the server's own lookup; redirect rules stay unchanged.
- Dependency #123 is closed; the issue has no comments.

### Follow-up candidates
_None._

## Whole run
- The order (#126 first) is right, because #126 changes the record the client tests of #125 create.
- Nothing was built or run for this review; the statements come from reading the code at the commit above. Docker is not available.
