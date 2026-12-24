Role: implementer
Commit: 96bb024 (merge is 61733db, alignment is 96bb024)
Verdict: #78: done; #83: done

Merge of `origin/main` (08da28c, #87) and alignment of the run's change with it. Everything else stands as described in `04-implementer.md` and `06-implementer.md`.

## #78

### Changes

| File | What changed | Criterion |
|---|---|---|
| `docs/architecture.md` (61733db, conflict) | "Upload" names both commands (this branch) and describes reading and scaling (#87). "It reads" became "`CoverClient` reads", because the subject was ambiguous after the sentence about the commands | - |
| `docs/concept.md` 6.2 (61733db, conflict) | Paragraph about scaling (#87), then the paragraph about covers from AniList with the sentence about existing series (this branch) | - |
| `docs/concept.md` 10 (61733db, conflict) | `/series/{id}` from this branch, `/volumes/{id}` from #87 | - |
| `docs/concept.md` 10 (96bb024) | `/series/{id}` also says that an uploaded photo above the size limit is scaled down | Add, replace |
| `tests/Tsundoku.Client.Tests/Features/Series/SeriesDetailPageTests.cs` (96bb024) | See Tests | Add, replace |

No production code was changed beyond the merge. Checked where the two changes meet:

- `SeriesDetailPage` uploads through `CoverClient.UploadAsync`, so it scales large photos down without a change. Its `accept` list is identical to that of `VolumeDetailPage`.
- `SeriesCoverForm` and the problem text use `VolumeDetail.CoverHint` and `VolumeDetail.CoverRefused`. The hint, which #87 changed in `en` and `de`, is therefore right on both pages.
- `CoverLimits.MaxImageMegabytes` (this branch) and `CoverLimits.MaxImageSize` (used by #87) are defined in one place.
- The way from AniList does not use `CoverClient` and is not affected by the scaling.

### Deviations from the plan

_None._ The plan predates #87; the tests for large photos are additions.

### Tests

- On the merge commit exactly one test failed: `SeriesDetailPageTests.UploadedCoverIsAssigned`, which expected the old hint. It now expects the text of #87.
- New: `SeriesDetailPageTests.LargePhotoIsStoredScaledDown` and `LargePhotoChosenBeforeLeavingIsAssigned`, the counterparts of the tests #87 added for volumes. They passed at once, because the behavior came with the merge.
- `RefusedCoverIsNotAssigned`: the case above 5 MB now explicitly stubs the browser as unable to read the image. Its expectations are unchanged.

### Repairs

_N/A._

### Follow-up candidates

_None._ For information: the text for a refused file still asks for an image "of at most 5 MB", although larger ones are scaled down. #87 kept this text deliberately (its description says so), so it was not changed here.

## #83

### Changes

_None._ #87 does not touch the editing or deletion of a series.

### Deviations from the plan

_None._

### Tests

_None._

### Repairs

_N/A._

### Follow-up candidates

_None_ beyond the one recorded in `00-lead.md`.

## Whole run

- `dotnet tool run reihitsu-format --check`: `0 of 356 file(s) need formatting.`
- `dotnet build -c Release`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`, after that build: client `Failed: 0, Passed: 543, Skipped: 0`; server `Failed: 0, Passed: 235, Skipped: 0`
- `SeriesDetailPageTests` ran five more times on its own and passed every time.
- Not run: the tests with `Category=Integration`, because Docker is not available.
- Not checked: the scaling function in `app.js` on the page of a series in a browser; the tests stub it. The repository has no JavaScript tests.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
