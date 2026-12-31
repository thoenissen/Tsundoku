Role: implementer
Commit: eefe729584cd93d2f3cf33a65d1ecfc2b3dc5e99
Verdict: done

## #29

### Changes

| File | What changed | Criterion |
|---|---|---|
| `docs/concept.md`, 6.2 | The sentence about the settings page stands at the end of the paragraph, so "It" refers to `SystemSetting` again | Note 2 of `07-reviewer.md` |
| `src/Tsundoku.Client/Features/Settings/SystemSettingsPage.razor` | The success text has the class `form__success` | Note 3 |
| `src/Tsundoku.Client/wwwroot/css/app.css` | New rule `.form__success` without a margin, used only by this text | Note 3 |

### Deviations from the plan

- `04-planner.md` allows CSS only if the browser check shows a need. The measured distance (below) is that need.

### Tests

No new or changed test: the distance is a layout property that bUnit does not see. The browser script now asserts it.

### Browser check

Script `/tmp/claude-0/s/201615350304/scratchpad/layout/check.js`, run on a new publish of the client; screenshots in `shots` next to it. The script additionally asserts 16 px between the message and the button in the states "saved" and "error".

- Before the change (previous publish): 168 checks, 6 problems. The success text was 28 px above the button at every size and in both languages, the error text 16 px.
- After the change: 168 checks, 0 problems. Both texts are 16 px above the button at 320, 390 and 1280 px width in `en` and `de`. The run covers all states of `06-implementer.md`, not only the affected one.
- Looked at by eye: `phone-de-saved.png` and `desktop-en-saved.png`.

### Follow-up candidates

Not addressed here, as instructed: note 1 of `07-reviewer.md` (hints without `aria-describedby`). The candidate about disabled text inputs from `06-implementer.md` is unchanged. No new ones.

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: "0 of 458 file(s) need formatting."
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: server 277 passed, client 898 passed; 0 failed, 0 skipped.
- Docker is not available, so the integration tests did not run. No server code changed in this round.

### Repairs

- Note 2: fixed, sentence moved.
- Note 3: fixed, margin removed.
