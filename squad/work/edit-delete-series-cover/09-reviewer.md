Role: reviewer
Commit: a692c26936614a35ad44c18af3fc5716f819487d
Verdict: #78: pass; #83: pass

Review after the merge of `origin/main` (08da28c, #87). The criteria were checked in `05-reviewer.md` and `07-reviewer.md` up to `1dfa7f0`; this review covers what the merge and the commits after it can affect.

## #78

### Scope

Head `a692c26`, base `origin/main` at `08da28c`. Reviewed: the resolution of the merge 61733db, the commit 96bb024, and the places where the run's change meets #87. The checkout was the named SHA, and the diff is what `08-implementer.md` describes. No production code changed after the merge.

- Merge: repeating it without a resolution gives conflicts only in `docs/architecture.md` and `docs/concept.md`. The resolved texts contain the statements of both sides. The code files of #87 are identical to `origin/main`, and both `SharedResources` files differ from it only by added entries.
- `SeriesDetailPage.UploadCoverAsync` uses `CoverClient.UploadAsync`, so large photos are scaled down here too. The file, the ID and the series are captured before the preparation starts, so the longer preparation reads no page state. The page allows no other change while it runs.
- `SeriesCoverForm` has the same `accept` list as the page of a volume and shows the hint of #87 in `en` and `de`. The Content Security Policy already allows the `blob:` images the scaling needs.
- The way from AniList does not use `CoverClient`.

### Findings

_None._

### Previous findings

- #1: closed since `07-reviewer.md`; the merge and the later commits do not touch it, and its test passes.

### Follow-up candidates

_None._

## #83

### Scope

As for #78. #87 changes nothing that editing or deleting a series uses.

### Findings

_None._

### Previous findings

- #2: closed since `07-reviewer.md`; `app.css` is unchanged since then.

### Follow-up candidates

_None_ beyond the one recorded in `00-lead.md`.

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 356 file(s) need formatting.`
- `dotnet build -c Release`, also with `--no-incremental`: `0 Warning(s)`, `0 Error(s)`
- `dotnet test -c Release --no-build --filter "Category!=Integration"`, after the first build: client `Failed: 0, Passed: 543, Skipped: 0`; server `Failed: 0, Passed: 235, Skipped: 0`
- In a copy of the repository:
  - `SeriesDetailPageTests` ran eight times; all 97 tests passed every time.
  - With `CoverClient` sending the original instead of the scaled image, `LargePhotoIsStoredScaledDown`, `LargePhotoChosenBeforeLeavingIsAssigned` and the large case of `RefusedCoverIsNotAssigned` failed.
  - With the page dropping the command once it was left, `LargePhotoChosenBeforeLeavingIsAssigned` and the upload case of `CoverChosenBeforeLeavingIsAssigned` failed.
  - On the merge commit 61733db, the only failing client test was `UploadedCoverIsAssigned`, as `08-implementer.md` states. 96bb024 corrects its expected hint to the text of #87, which is no weakening. The added stub in `RefusedCoverIsNotAssigned` leaves its expectations unchanged.
- Not run: the tests with `Category=Integration`, because Docker is not available. The merge and the later commits change no server code. CI is the authoritative run.
- Not checked: the scaling function in `app.js` in a browser, the layout in a browser, and the real AniList API.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
