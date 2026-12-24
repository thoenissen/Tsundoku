Role: reviewer
Commit: 36dcfd11555226e4eb92a50fdb22306fd7ba84f5
Verdict: pass

## Scope
Head `36dcfd11555226e4eb92a50fdb22306fd7ba84f5`, base `origin/main` at `2daf40b7c54858c8678db99e4de2ac4062e74d5c`; full review of #85. The checkout is the named head, and the diff is what `04-implementer.md` describes.

## Findings
| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 1 | note | `CoverClient.UploadAsync`, `IsScalable` | Only the declared type is checked before scaling. A 6 MB GIF or BMP named `.jpg` is declared as `image/jpeg`, decoded by Chrome and stored as a scaled JPEG. The same file within 5 MB is refused by the server, which checks the signature, and before the change the large one was refused too. The comment "images of other types [...] are not allowed, whatever their size is" is therefore only true for the declared type. | Not blocking: the issue refuses files that "cannot be read as an image", this one can be read, and what is stored is a valid JPEG. Either say "declared" in the comment, or check the signature before scaling. |

No blocking finding.

## Previous findings
_N/A._

## Checks run
- `dotnet tool run reihitsu-format --check`: `0 of 348 file(s) need formatting.`, exit code 0.
- `dotnet build -c Release`: 0 warnings, 0 errors.
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: `Tsundoku.Client.Tests` 465 passed, `Tsundoku.Server.Tests` 230 passed, none failed or skipped. The integration tests did not run, because Docker is not available.
- Test effectiveness, by changing `CoverClient` in a copy outside the repository and running `CoverClientTests` and `VolumeDetailPageTests` (69 tests):

| Change | Failing tests |
|---|---|
| Limit compared with `>=` instead of `>` | 2 |
| Declared type not checked | 3 |
| Result sent with the original type instead of `image/jpeg` | 3 |
| Result of the scaling ignored | 8 |
| First check of `MaxSourceSize` removed | 0; the outcome is the same, because `OpenReadStream(MaxSourceSize)` refuses the file as well |

- `scaleDown` from `app.js` in Chrome with own files: EXIF orientation 6 came out upright (1067 x 1600); transparent area white; 1600 x 1600 pixels of noise 1.8 MB; an image of 1 x 30000 pixels became 1 x 1600; an image of 300 x 300 pixels kept its dimensions; random bytes and an SVG declared as JPEG gave `null`; GIF and BMP declared as JPEG were converted (finding 1).
- Published client of this head in Chrome with the server's Content Security Policy and a stubbed API, using a copy of the implementer's script and its files: all nine cases of the table in `04-implementer.md` gave the same outcome, including the file of 50 MB + 1 byte (refused) and leaving the page while the photo is scaled (stored and assigned afterwards).
- Read: `VolumeDetailPage` as the only caller, the server's `CoverImageContent`, the localization in `en` and `de`, and the changes to the concept and the architecture document. They agree with the code and with the maintainer's answers in `00-lead.md`. The implementer's `ReadAsync` differs from the plan as listed there and is justified by note 2 of the plan review.
- Not checked: Safari, Firefox and a phone.

## Follow-up candidates
_None._
