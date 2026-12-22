Role: implementer
Commit: f4f97688843b182c4b46bae72ecadd9ebab5251f
Verdict: done

First repair round, for `07-reviewer.md`. Only tests changed; the production code is the one of `b19af0d`.

## #17

### Changes

| File | What changed | Criterion |
|---|---|---|
| `tests/Tsundoku.Server.Tests/Features/Covers/CoverImageDownloaderTests.cs` | New test for redirects, stricter test for oversized images | Invalid types and oversized images are rejected |
| `tests/Tsundoku.Server.Tests/Features/Covers/FakeCoverServer.cs` | `ReleaseResponses` removed | Test helper |

### Deviations from the plan

_None._

### Tests

- New: `CoverImageDownloaderTests.RedirectIsNotFollowed`.
- Changed: `OversizedImageIsRejected` also checks the inner exception; `UnsuccessfulResponseIsReported` keeps its cases, only its comment changed.

Each setting was changed temporarily in `CoverExtensions.cs` to see the tests fail:

| Changed setting | Failing tests of `CoverImageDownloaderTests` |
|---|---|
| `AllowAutoRedirect = true` | `RedirectIsNotFollowed` |
| `MaxResponseContentBufferSize = int.MaxValue` (the default of `HttpClient`) | `OversizedImageIsRejected`, both cases |

### Repairs

| # | Result | How |
|---|---|---|
| 8 | fixed | `RedirectIsNotFollowed` creates the handler registered by `AddTsundokuCovers` through `IHttpMessageHandlerFactory`, without the stub, follows `InnerHandler` to the `SocketsHttpHandler` and asserts `AllowAutoRedirect`. The comment of `UnsuccessfulResponseIsReported` no longer claims that a redirect is not followed. |
| 9 | fixed | `OversizedImageIsRejected` asserts that the inner exception is the `HttpRequestException` with `ConfigurationLimitExceeded`, with and without a declared length. |
| 10 | fixed | `ReleaseResponses` is removed. `HoldResponses` now sets a flag that leaves requests unanswered until they are cancelled or time out, and its comment says so. |

### Follow-up candidates

_None._

## #72

### Changes

_None._ The repair of finding 8 also covers the third criterion of this issue, because its endpoint uses the same downloader.

### Deviations from the plan

_None._

### Tests

As for #17.

### Repairs

As for #17.

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --force -- <both changed files>`: `Formatted 0 of 2 file(s).`
- `dotnet tool run reihitsu-format --check`: `0 of 220 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 83 passed, server 225 passed, 0 failed

Docker is not available, so the integration tests did not run in this round.

### Notes

- The prompt carried no intended solution, suspected cause or hoped-for verdict.
