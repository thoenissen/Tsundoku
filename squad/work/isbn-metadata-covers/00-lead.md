Role: lead
Commit: 5a586b0
Verdict: running

## Issues

- #119 Show and store the covers of the metadata lookup. Depends on #33 (closed). No comments.
- #120 Find covers for German volumes in the metadata lookup. Depends on #33 (closed) and #119 (this run). No comments.
- #121 Tell the administrator that Google Books needs an API key. Depends on #33 (closed). No comments.

## Maintainer answers

Instructions given with the run:

- One run, one pull request; the maintainer merges.
- #37 follows directly after this run. It is meant to show the covers and take them over when a volume is created. #37 itself is not part of this run.
- The layout of the changed pages is additionally checked in Chromium against a stubbed API, in phone and desktop width, in German and English.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| The Chromium layout check is done by the implementer and verified by the reviewer | The lead performs no role | Lead |

## Follow-up candidates

- Prefer the larger cover when several sources have one (`01-planner.md`, #120)

## Next step

Plan reviewer reviews `01-planner.md` (`02-plan-reviewer.md`).
