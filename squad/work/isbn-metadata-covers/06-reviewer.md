Role: reviewer
Commit: 05a936221664742c1b25dea423fb42282b7d1fbf
Verdict: pass (#119: pass; #120: pass; #121: pass)

Repair round. The checkout matches the named SHA, and the diff matches `05-implementer.md`.

## #119

### Scope

Repair delta against `ffe785d`, head `05a9362`, base `origin/main` (`5a586b0`). The repair stays within finding 8. Beyond the test, it adds one constructor parameter and one registration in production code; the handover lists and justifies this.

### Findings

_None._

### Checked

- **Behavior of the application:** unchanged. `TryAddSingleton(TimeProvider.System)` is the registration the other features use, and only the clock of the common token is injected. `HttpClient.Timeout` still limits each request in real time.
- **`TimeoutIncludesRedirects`:** no longer depends on real time. `FakeTimeProvider.Advance` cancels the token synchronously: the first request ends at 18 s, the second at 36 s of 30 s. The assertions are unchanged.
- **Other tests with a stubbed clock and the downloader:** `AniListLinkServiceTests` advances it by at most 10 s while a cover is requested, below the 30 s of a download. `AniListLinkEndpointsTests` waits for recorded timers only in a test that downloads nothing. `AniListEndpointsTests` and `ReadingProgressTestBase` pass as well.
- **Other users of `FakeCoverServer`:** without `TakeTime` a request takes no time, as before. `DelayResponses` has no caller left.
- **Documentation:** `docs/concept.md` and `docs/architecture.md` describe the limit of the whole download, which still holds.

### Previous findings

- #8: closed.

### Follow-up candidates

_None._

## #120

### Scope

Not changed by the repair; the result of `04-reviewer.md` stands.

### Findings

_None._

### Previous findings

_N/A._

### Follow-up candidates

_None_ beyond #123, which is already created.

## #121

### Scope

Not changed by the repair; the result of `04-reviewer.md` stands. The layout check was not repeated, because the client and the resource files are the same as in `ffe785d`.

### Findings

_None._

### Previous findings

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | 0 of 605 files need formatting |
| `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Server 491 passed, client 1172 passed, 0 failed |
| All server tests in a separate clone, `PostgreSqlFixture` changed there to a local PostgreSQL 16, analyzers off | 787 passed, 12 failed |
| `CoverImageDownloaderTests`, 15 times in the clone | 22 passed each time |

- The 12 failures need Docker: 11 in `ContainerImageTests`, and `PostgreSqlContainerTests.ContainerExecutesQueries`. They run only in CI, as does everything against `postgres:19`.

### Effectiveness of the repaired test

Three changes to `CoverImageDownloader` in the clone, one at a time, each made `TimeoutIncludesRedirects` fail and no other test of the class: no common token, a new token for each request, and the clock of the system instead of the injected one.
