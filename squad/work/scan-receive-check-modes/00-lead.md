Role: lead
Commit: d578a4888226be0bfbc6673d95e8b85ccfac387a
Verdict: running

## Issues

- #35 "Scan mode: Receive": depends on #34 (closed) and #24 (closed). No comments.
- #36 "Scan mode: Check": depends on #34 (closed). No comments.

Maintainer's instructions for the run, from the prompt that started it:

- #35 and #36 are implemented in one run with one pull request; the maintainer merges.
- The assignment flow for unknown ISBNs that #35 refers to is only created later, in #37. It is not part of this run.
- The layout of the changed pages is additionally checked in Chromium against a stubbed API, in phone and desktop width, in German and English.

## Maintainer answers

Q1 to Q5 of `01-planner.md` were asked in the chat. The maintainer chose option A for all of them:

- Q1: Receive shows an unknown ISBN as a notice with its own sound and the hint to enter the ISBN on the page of the volume; nothing is kept.
- Q2: Check lists the missing volumes of all editions of the series, grouped by edition, the scanned one first.
- Q3: Receive always plays a sound and vibrates where supported; there is no setting.
- Q4: Check says that no volume has the ISBN, hints that the volume can still be in the collection, and links to the search of the collection. The concept is changed accordingly.
- Q5: Undo restores everything, so the order item is open again. The concept, section 7.1, is extended.

Also presented, without an objection: Receive is the default mode; the mode and the session list last until the app is reloaded; an undone entry leaves the list; Check gives no sound or vibration.

## Decisions

| Decision | Reason | Source |
|---|---|---|
| The implementer performs the Chromium layout check and records how and with what result; the reviewer checks the layout independently. Check scripts and screenshots stay outside the repository. | The lead performs no role; the check belongs to making and reviewing the change. | Maintainer's instruction on the layout check |
| Accepted as consequences of the findings, and named to the maintainer in the chat and under `Review notes` of the pull request: switching the mode removes the last result; a hint then says to scan a book again that is still in front of the camera; Check shows a silent line when changes made in Receive may not have been saved | They keep the page from showing a wrong result and change no domain rule | `03-plan-reviewer.md` #2, #4, #5; `04-planner.md` |
| The implementer settles the notes #11 to #14 without another plan revision and records each one | The plan is approved and the notes are internal | `05-plan-reviewer.md` |
| Accepted: the result card shows the outcome above the title | Keeps the outcome visible on a phone, as the plan requires | `06-implementer.md` |
| Finding #2 is repaired in this run: undo is not offered when the server's answer shows that the receipt may not be the scan's own. The entry stays in the list, and the status can still be changed on the page of the volume. Named to the maintainer in the chat and under `Review notes` | It upholds the rule the maintainer approved in Q5 (undo reverts what this receipt did) and the second criterion of #35; an undo that is missing in a doubtful case does no damage, a wrong one does | `07-reviewer.md` #2 |
| Accepted: no undo either when a repeated receipt is answered with `Duplicate`, including the changed expectation in `UnansweredReceiptIsRepeatedWithSameCommand` | The answer does not show whose receipt it was, so the decision on #2 applies. The changed expectation follows the decided behavior and weakens no check. Named under `Review notes` | `08-implementer.md` |
| Finding #3 is repaired in this run: undo is not offered once the store shows that the volume's current receipt is no longer the one of the scan. Without a pull since, the client cannot know about the other receipt; that rest is covered by "last write wins" in section 9 of the concept and accepted | Defect in code that is new in this run; same rule as for #2 | `09-reviewer.md` #3 |
| Finding #4: the rule of #2 holds without an exception. Undo is offered only when the answer of the server shows that the receipt is the scan's own, also for a scan after an unconfirmed undo. The expectations of `RescanAfterUnconfirmedUndoReceivesVolume` that contradict this are changed; that the volume ends up received stays asserted. The concept names no exception | One rule is simpler to state and to check, and a missing undo does no damage | `09-reviewer.md` #4 |
| Accepted: both deviations of the second repair round ("Try again" of an unconfirmed undo disappears once the store shows another receipt; a later undo restores the status shown at the scan) | Both follow from the rule of #2 to #4. Named under `Review notes` | `10-implementer.md` |
| Accepted as remaining: the cases listed in `10-implementer.md` as what remains, including the theoretical one that needs a lost undo, a scan while it runs, and three changes elsewhere within moments | Covered by "last write wins" in section 9 of the concept; the status can be corrected on the page of the volume; more code would not be in proportion | `10-implementer.md` |
| Note #5 is not repaired | Covered by the remaining cases accepted above | `11-reviewer.md` #5 |
| Note #6 is corrected by the implementer without another review, because only a documentation comment changes | The comment must describe the code | `11-reviewer.md` #6 |

## Environment

- `gh issue view` and `gh pr` are refused here; only REST works: `gh api repos/thoenissen/tsundoku/issues/<N>` and `.../issues/<N>/comments`.
- Docker is not available; integration tests run in CI only.
- Chromium and Playwright are pre-installed: `require('playwright')` works from any directory, `chromium.launch()` needs no options. Nothing has to be installed.
- Temporary files go below `/tmp/claude-0/s/046496255150/scratchpad`.

## Follow-up candidates

None. The candidate of `08-implementer.md` (undo of a later receipt by somebody else) became finding #3 of `09-reviewer.md` and is repaired in this run. It also occurs after a pull, other than the candidate said.

## Next step

The review passed. The implementer corrects the comment of note #6 and writes `12-implementer.md`; then publish. There are no follow-up candidates to decide.
