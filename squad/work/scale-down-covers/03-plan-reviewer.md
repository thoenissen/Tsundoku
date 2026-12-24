Role: plan-reviewer
Commit: 79c79beecda4219bdbf14d96786f01fd266c4711
Verdict: approve

## #85

### Findings
| # | Severity | Plan section | What is wrong | Evidence | Suggestion |
|---|---|---|---|---|---|
| 1 | note | Tests, `LargePhotoChosenBeforeLeavingIsAssigned` | The plan does not say how the test knows that scaling has started. Leaving the page earlier would test another moment, or make the test depend on timing. | `StartUpload` runs on another thread (`Task.Run`). The existing leaving tests wait for a signal from `DelayUpload` through `WaitForRequestAsync`; there is no counterpart for a JavaScript call, and no request is sent yet at this point. | Signal the invocation, for example from the matcher of `JSInterop.Setup`, and wait for it before `DisposeComponentsAsync`. `StartUpload` also needs parameters for content and type, because it always sends the small `_image`. |
| 2 | note | Approach, `ReadAsync` | An initial capacity avoids reallocation, but `buffer.ToArray()` still copies the whole file, so an original of 50 MB takes 100 MB at the peak. The plan itself names memory as the reason for the bound. | `CoverClient.ReadAsync` ends with `buffer.ToArray()`. | Read into one array of `file.Size` bytes, for example with `ReadExactlyAsync`; its `EndOfStreamException` is an `IOException`, which is already handled. |
| 3 | note | Approach, `UploadAsync` | The plan does not say that the declared media type is compared without regard to case. | The server lowercases it in `CoverImageContent.IsAllowedContentType`. Browsers report lowercase types, so the effect is small. | Compare case-insensitively, so that large and small files follow the same rule. |

No blocking finding.

### Previous findings
_N/A._

### Maintainer questions
_None._ Both earlier questions are answered in `00-lead.md`, and the plan follows the answers.

### Checked
- **Coverage:** compared every acceptance criterion and scope item of the issue (no comments) with the plan. Each has a named test or, for the JavaScript itself, a recorded browser check. The German hint has no test of its own; `SharedResourcesTests` only proves that the key and its placeholders exist in both languages.
- **Premise, `RequestImageFileAsync`:** read `toImageFile` in `blazor.webassembly.js` 11.0.1. Its `onerror` handler never settles the promise, and files are looked up through `_blazorFilesById` of the input element. Both match the plan. The two timed cases in its table were not repeated.
- **Premise, own function:** ran a sketch written from the plan's steps in Chrome 159. A 12.2 MB JPEG of 4000 x 3000 pixels became 1600 x 1200 and 0.8 MB; 1600 x 1600 pixels of noise became 1.8 MB; 6 MB of random bytes gave `null`. EXIF orientation, transparency, WebP and 48 MP were not repeated; the implementer's check covers the first two.
- **Premise, code:** read `CoverClient`, `VolumeDetailPage`, `CollectionPage.PrepareAndSubmitAsync`, `CoverEndpoints`, `CoverImageContent`, `ClientTestContext` and `StubHttpMessageHandler`. The described behavior holds: the server also refuses undeclared types, `img-src` allows `blob:`, the largest cover is shown at 128 x 192, and requests are recorded with their bytes. #22 is closed.
- **Concept:** read the cover paragraphs of 6.2 and the row `/volumes/{id}` of 10. The server limit and the stored types stay; the new client behavior is listed as a concept change.
- **Conventions:** no entity, migration, setting or environment variable. The page still uses only `CoverClient` and the command. The hint changes in `en` and `de`.
- **Tests:** the tests for scaling, for leaving during scaling and for the hint fail without the change. The tests for unchanged, unsupported and oversized files pass today and guard against regressions. No behavior needs the database.
- **Simplicity:** one JavaScript function and `IJSRuntime` as seam, following `ConnectivityService`. The built-in method would be smaller but fails two criteria.
- **Open questions:** no maintainer decision is taken silently. Output format, edge length and quality are reasoned and go into the concept.

### Follow-up candidates
_None._
