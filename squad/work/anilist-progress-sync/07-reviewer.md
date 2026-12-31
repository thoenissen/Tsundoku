Role: reviewer
Commit: 460f30f90e63dd625e7f4a6e171f6db1421fd631
Verdict: pass

# #31

## Scope

Repair delta of head `460f30f90e63dd625e7f4a6e171f6db1421fd631` against `bd49ac9dd903a3d9b289480fabf9a7b2ad3d9b0b`; base `origin/main` (`cefe6011228847cd5d7de01d3b7a1cb46c828701`). Outside `squad/work/` the delta is one line in `docs/anilist.md`, as `06-implementer.md` describes. The scope of the repair did not grow, so the code of the run was not reviewed in full again.

## Findings

_None._

## Previous findings

- #1 (note): `closed`. The sentence now reads "Your progress stays, but is not updated until you link the account again." By reading the code, it holds:
  - An expired link keeps its progress: `ReadingProgressSyncService.ExpireLinkAsync` only sets `AniListTokenExpiresAt`.
  - It is not updated: `ReadingProgressBackgroundService.GetLinkedUsersAsync` leaves expired links out, and `ReadingProgressSyncService.FindAccountAsync` refuses them, which covers the manual sync as well.
  - It agrees with `docs/concept.md` 8.1 ("The progress stays, and the user is left out until the account is linked again") and with the paragraphs on **Link again** and **Unlink** in the same document.

## Checks run

- `dotnet tool run reihitsu-format --check`: "0 of 516 file(s) need formatting.", exit code 0.
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 349 passed, client 951 passed, none failed or skipped.
- Integration tests: not run in this round, because Docker is not available. No file below `src/` or `tests/` changed since `bd49ac9`, so the results in `05-reviewer.md` (258 passed against PostgreSQL 16, 10 that need Docker) are the latest ones. CI has to run all of them.

## Follow-up candidates

_None beyond the two already listed in `00-lead.md`._
