Role: lead
Commit: 4bcbae9e1d006e38150bf8c4ba3cc1a686f19bcc
Verdict: running

## Issues
- #32 "Read state resolution and per-user display" (label `client`). Depends on #31 (closed) and #21 (closed). No comments.
- #111 "Button for the manual AniList sync" (label `client`). Depends on #31 (closed) and #32 (part of this run, implemented first). No comments.

No open pull request or branch claims either issue.

## Maintainer answers
- Standing instruction for this run: the layout of the changed pages is additionally checked in Chromium against a stubbed API, at phone and desktop width, in German and English. Scripts and screenshots of this check stay out of the repository.
- 1. Whose read state may a user override? Only their own; the server rejects a command for somebody else.
- 2. Marker for "currently reading" on a tile? A book icon together with the user's avatar, set apart from the avatars of the readers.
- 3. Users in the change feed? Yes, with ID, display name and avatar only; the concept changes in the same pull request.
- 4. Rules of 7.2? Both change, in the concept as well: volume 0 is read only from progress 1; `REPEATING` counts as completely read, like `COMPLETED`. It was explained that a user who reads a series again then gets no "currently reading" marker.
- Announced without objection: a letter replaces a missing avatar; the volume page lists every user, those without AniList as unread until they set an override.

## Decisions
| Decision | Reason | Source |
|---|---|---|
| The implementer performs the Chromium layout check, the reviewer repeats it independently | The maintainer asks for it; the lead performs no role | lead |

| The change feed carrying users (ID, display name, avatar) is asked as a question | It replaces a statement of the concept, section 9; a deviation from the concept is the maintainer's | `01-planner.md` |
| The two gaps of 7.2 (volume 0, `REPEATING`) are asked now instead of as follow-ups | They are domain rules that this run implements for the first time and shows to users | `01-planner.md` |
| Notes 1, 2, 4 and 5 of the plan review are taken into the implementation without a plan revision; note 3 stays as planned | Small and internal; note 3 is acceptable according to the review itself | `03-plan-reviewer.md` |
| Repair round 1 covers findings #1 (blocking) and #2 (note) of the review | Both are in the same style rules of the volume tile; the uneven numbers are introduced by this change | `05-reviewer.md` |
| Note #3 of the second review (wording of one style comment) is not repaired | It does not justify another repair and review round | `07-reviewer.md` |

## Follow-up candidates
- 7.2: volume 0 and `REPEATING` (`01-planner.md`); part of this run (maintainer answer 4).
- The problem bar (`.action-bar`) on `/volumes/{id}`, probably also on `/series/{id}`, touches the last buttons of the page without a gap when scrolled to the end; existed before this run (`04-implementer.md`, confirmed for `/volumes/{id}` in `05-reviewer.md`). Undecided.
- German status button "Wunschliste" sticks out of its button at 768 px on `/volumes/{id}` and `/series/{id}`, because `.volume-status-buttons` switches to four columns at 48rem next to the side navigation; existed before this run (`05-reviewer.md`). Undecided.
- In German at 320 px, the labels of the bottom navigation touch each other; existed before this run (`06-implementer.md`). Undecided.

## Next step
Review passed (`07-reviewer.md`, both issues). Waiting for the maintainer's decision on the three undecided follow-up candidates (recommended: one common issue). Then delete `squad/work/read-state-anilist-sync/` and open the pull request.
