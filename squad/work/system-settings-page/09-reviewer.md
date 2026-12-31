Role: reviewer
Commit: 58dbdb9a1a4a213035cd7297fd5fb4b67f9fbc0d
Verdict: pass

## #29

### Scope

Head `58dbdb9a1a4a213035cd7297fd5fb4b67f9fbc0d`, base `origin/main`; repair delta against `62e38632f624982ccfca1306b63f5d905b50d9db`. Outside `squad/work/` the delta is what `08-implementer.md` lists: one paragraph in `docs/concept.md`, one class in `SystemSettingsPage.razor`, one rule in `app.css`. The scope did not grow, so the rest of the change was not reviewed again.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|

_None._

### Previous findings

- #1: open, a note. Not part of the repair; `00-lead.md` lists it as a follow-up candidate.
- #2: closed. In `docs/concept.md` 6.2, "It does not derive from the common base entity" follows the sentence about `SystemSetting` again. The moved sentence is unchanged and its link to 5.1 is intact.
- #3: closed. Measured below.

### Repair

- `.form__success` is used only by `#system-settings-saved`, so no other page changes. The `id` and `role="status"` of the text are unchanged.
- The deviation "CSS only if the browser check shows a need" is justified by the measured distance.
- No new test: bUnit does not evaluate CSS, and the behavior of the page did not change. The existing page tests still cover the success text.

### Layout check

Script `/tmp/claude-0/s/201615350304/scratchpad/layout-review-2/review.js`, the script of `07-reviewer.md` with an added check of the distance between message and button, on an own publish of the head; screenshots in `shots` next to it.

- 390x844 and 1280x900, each in `de` and `en`, all states of `07-reviewer.md`: 80 checks, 0 failed.
- Saved, rejected and save failed: the message is 16 px below the last card and 16 px above the button, at both sizes and in both languages.
- The same script on the publish of the previous review fails exactly 4 checks: the success text is 28 px above the button at both sizes and in both languages.
- Looked at: saved in all four combinations; rejected in `phone-de` and `desktop-en`; save failed in `phone-en` and `desktop-de`. Success and error text sit at the same place, and nothing is cut off on the page. The other screenshots were only checked by the script.

### Follow-up candidates

No new ones. The two in `00-lead.md` still apply: disabled text inputs without a `:disabled` rule, and hints without `aria-describedby`.

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: "0 of 458 file(s) need formatting."
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 277 passed, client 898 passed; 0 failed, 0 skipped.
- Docker is not available, so the integration tests did not run; CI has to confirm them. The repair changes no server code.
