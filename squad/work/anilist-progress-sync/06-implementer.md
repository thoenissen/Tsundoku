Role: implementer
Commit: ccbfaeeeb61b57ae85b80423147659db8bddbdcd
Verdict: done

# #31

## Changes

| File | What changed | Criterion |
|---|---|---|
| `docs/anilist.md` | One sentence on the reading progress of an expired link | Documentation; finding 1 of `05-reviewer.md` |

## Deviations from the plan

_None._

## Tests

_None; only documentation changed._

## Checks run

- `dotnet tool run reihitsu-format --check`: "0 of 516 file(s) need formatting", exit code 0.
- Build and tests were not run again, because no code changed since the results in `05-reviewer.md`.

## Repairs

- Finding 1 (note): `fixed`. The sentence now reads "Your progress stays, but is not updated until you link the account again."

## Follow-up candidates

_None beyond the ones listed in `00-lead.md`._
