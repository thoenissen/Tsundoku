Role: lead
Commit: f241e81b4f24531b117cca8b044926c81c9f2349
Verdict: running

## Issues

- #29 "System settings page" (open). Depends on #8 (closed) and #10 (closed). No comments.

## Run instructions

- The layout of the changed pages is additionally verified in Chromium against a stubbed API, at phone and desktop width, in German and English. The implementer does this and records it; the reviewer repeats it on the final tree. Scripts and screenshots stay outside the repository.

## Maintainer answers

1. How the page treats a stored secret: option A of `01-planner.md`. The field stays empty with a hint that a value is stored; clearing the AniList client ID removes ID and secret together; a checkbox removes the Google Books key; everything applies with "Save".
2. A setting overridden by the server configuration: option A of `01-planner.md`. The field is disabled and says that the server configuration sets it.

## Decisions

| Decision | Reason | Source |
|---|---|---|

## Follow-up candidates

_None yet._

## Next step

Planner folds the answers into `02-planner.md`; then the plan reviewer writes `03-plan-reviewer.md`.
