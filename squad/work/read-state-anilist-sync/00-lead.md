Role: lead
Commit: 4bcbae9e1d006e38150bf8c4ba3cc1a686f19bcc
Verdict: running

## Issues
- #32 "Read state resolution and per-user display" (label `client`). Depends on #31 (closed) and #21 (closed). No comments.
- #111 "Button for the manual AniList sync" (label `client`). Depends on #31 (closed) and #32 (part of this run, implemented first). No comments.

No open pull request or branch claims either issue.

## Maintainer answers
- Standing instruction for this run: the layout of the changed pages is additionally checked in Chromium against a stubbed API, at phone and desktop width, in German and English. Scripts and screenshots of this check stay out of the repository.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The implementer performs the Chromium layout check, the reviewer repeats it independently | The maintainer asks for it; the lead performs no role | lead |

| The change feed carrying users (ID, display name, avatar) is asked as a question | It replaces a statement of the concept, section 9; a deviation from the concept is the maintainer's | `01-planner.md` |
| The two gaps of 7.2 (volume 0, `REPEATING`) are asked now instead of as follow-ups | They are domain rules that this run implements for the first time and shows to users | `01-planner.md` |

## Follow-up candidates
- 7.2: volume 0 and `REPEATING` (`01-planner.md`); asked now as question 4.

## Next step
Waiting for the maintainer's answers to four questions:
1. Whose read state may a user override: only their own (recommended), or everybody's.
2. Marker for "currently reading" on a tile: book icon with the user's avatar (recommended), or one icon without a user.
3. Users (ID, display name, avatar only) in the change feed (recommended), against section 9 of the concept.
4. 7.2: volume 0 is read only from progress 1, and `REPEATING` counts as read like `COMPLETED` (recommended), or 7.2 as written.

Then the planner writes a new plan with the answers, followed by the plan reviewer.
