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

Answered during the run:

- Follow-up candidate "prefer the larger cover": create an issue. Created as #123.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| The Chromium layout check is done by the implementer and verified by the reviewer | The lead performs no role | Lead |
| Notes 1, 2, 3, 4, 5 and 7 of `02-plan-reviewer.md` are applied in the implementation without a plan revision; note 6 needs no change | They add tests and documentation and do not change the approach; the concept has to describe the new way of storing a cover in this pull request | `02-plan-reviewer.md` |
| Note 7: the English hint uses "Deutsche Nationalbibliothek", the name the English documentation uses | One name for the same source | `02-plan-reviewer.md` |
| Note 8 of `04-reviewer.md` is routed as a repair | A test that depends on a margin of 400 ms can fail on a busy CI runner | `04-reviewer.md` |

## Follow-up candidates

- Prefer the larger cover when several sources have one (`01-planner.md`, #120): issue #123

## Next step

A fresh reviewer reviews the repair (`06-reviewer.md`), then the pull request is opened.
