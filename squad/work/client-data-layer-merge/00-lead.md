Role: lead
Commit: 9876047a546a2aa2ef2953647678b92086d852f9
Verdict: running

## Issues

- #18 Client data layer, command API and change feed; implemented in pull request #77, which conflicts with `main` at d3751738eded734b7a3efa75d8e739f81b4b6ce0 (#76, cover storage and AniList cover cache). The earlier handovers of the run are in the git history under `squad/work/client-data-layer/` (last present in the parent of 9876047).

## Maintainer answers

- A change to an entity another user has deleted in the meantime: the deletion stands; the later change is refused and logged.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| Merge `origin/main` into the branch, never rebase | Lead playbook | `squad/lead.md` |

## Follow-up candidates

- #19 and #22 do not say that the commands need a way to assign a cover, nor what happens when a command refers to a cover ID that is not stored (`01-implementer.md`); undecided.

## Next step

A fresh reviewer reviews the merge and writes `02-reviewer.md`.
