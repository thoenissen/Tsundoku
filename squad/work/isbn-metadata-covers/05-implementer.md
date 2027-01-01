Role: implementer
Commit: 9fbf4b0
Verdict: done

Repair round for note 8 of `04-reviewer.md`. Only #119 is affected.

## #119

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/Covers/CoverImageDownloader.cs` | The token that limits the whole download uses the injected `TimeProvider` | Note 8 |
| `src/Tsundoku.Server/Features/Covers/CoverExtensions.cs` | `TryAddSingleton(TimeProvider.System)`, as in the other features | Note 8 |
| `tests/Tsundoku.Server.Tests/Features/Covers/FakeCoverServer.cs` | `TakeTime` replaces `DelayResponses`: each request advances a stubbed clock | Note 8 |
| `tests/Tsundoku.Server.Tests/Features/Covers/CoverImageDownloaderTests.cs` | `TimeoutIncludesRedirects` uses the stubbed clock and the default timeout | Note 8 |

The application uses the clock of the system, so its behavior is unchanged.

### Deviations from the plan

- The repair changes production code (one constructor parameter), not only the test. A wider margin, as the reviewer suggested, would have kept the dependency on real time.

### Tests

- `TimeoutIncludesRedirects`: each request takes 60 % of the timeout on the stubbed clock, so the second one exceeds it. The assertions are unchanged: `DownloadFailed` caused by a cancellation, and exactly two requests. The test no longer waits in real time.
- With the common token removed from the requests and the body, the test fails ("No exception was thrown"); the other 21 tests of the class pass. The change was reverted.

### Repairs

- **8:** fixed, see above.

### Follow-up candidates

_None._

## #120

No change.

## #121

No change. The layout check was not repeated, because the client is unchanged.

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | 0 of 605 files need formatting |
| `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Server 491 passed, client 1172 passed, 0 failed |
| Server tests below `Features` including integration tests, `PostgreSqlFixture` temporarily pointed at a local PostgreSQL 16, warnings not treated as errors | 668 passed, 0 failed |

- The last run includes `AniListLinkServiceTests`, whose stubbed clock the downloader now uses as well.
- Docker is not available, so the integration tests against `postgres:19` and the tests of the container image run only in CI. The change of the fixture is reverted and was not committed.
