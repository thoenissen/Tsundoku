Role: reviewer
Commit: ffe785db54b392a6451164498620de1d45104853
Verdict: pass (#119: pass; #120: pass; #121: pass)

Full review of `ffe785d` against `origin/main` (`5a586b0`, also the current `main` on GitHub). The checkout matches the named SHA, and the diff matches `03-implementer.md`. Finding numbers continue those of `02-plan-reviewer.md`.

## #119

### Scope

Full review.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 8 | note | `tests/Tsundoku.Server.Tests/Features/Covers/CoverImageDownloaderTests.cs`, `TimeoutIncludesRedirects` | The test depends on real time: 600 ms per response with a limit of 1 s. If a busy runner delays the first request by more than 400 ms, only one request is recorded and the last assertion fails. It did not happen in any run of this review. | Widen the margin, for example the same ratio with a few seconds, if it ever fails in CI. |

### Checked

- **Criteria:** all three hold. `GET` and `PUT` take only the ISBN and the ID; the address comes from `MetadataLookupService`. `SecurityHeadersMiddleware` is unchanged, and the header is asserted literally.
- **Redirects:** scheme, default port, and host are checked for every hop, relative targets are resolved first, and the response of each hop is disposed. A redirect without `Location` stays a failed download. `AllowAutoRedirect` stays off.
- **Addresses:** both sources with covers return only `https` addresses, so `DownloadAsync` cannot throw `ArgumentException` for them.
- **Real chain:** requested three ISBNs at Open Library with `curl`. Each took two redirects over `archive.org` to a host below `us.archive.org` and ended with a JPEG.
- **Security:** both endpoints require a user, and only `GET` below `/api/metadata/covers` is exempt from the anti-CSRF header. Errors carry no cache headers.
- **Notes 1 to 4** of the plan review are applied. The deviation in `MissingCoverIsReported` is listed and justified.

### Previous findings

_N/A._

### Follow-up candidates

_None._

## #120

### Scope

Full review.

### Findings

_None._

### Checked

- **Criteria:** both hold. Only `CoverImageUrl` is copied; the tests compare every other value with the result of the DNB alone.
- **Failures:** a failure before the first result still counts after a cover was found. A failure during the search counts only without a cover. The cache follows from that without a change.
- **Changed test:** `LaterProvidersAreNotAsked` asserted the rule the issue replaces. The new tests cover the DNB case, so nothing was weakened.
- **Record instead of class:** the JSON and the handling of unreadable cache content stay the same.
- **Note 5** is applied in `docs/architecture.md`.

### Previous findings

_N/A._

### Follow-up candidates

_None_ beyond the one in `01-planner.md`.

## #121

### Scope

Full review.

### Findings

_None._

### Checked

- **Criteria:** both hold. The hint is always shown, and the key exists in `en` and `de` with the same meaning.
- **Changed test:** `MissingValuesHaveNoHints` still asserts that no hint mentions a stored value.
- **Note 7** is applied.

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

- The 12 failures need Docker: 11 in `ContainerImageTests`, and `PostgreSqlContainerTests.ContainerExecutesQueries`. They run only in CI, as does everything against `postgres:19`.
- Two earlier runs in the clone had 6 and 4 more failures, all in `SystemSettingsServiceTests`. In the second run the error was "too many clients already". All fixtures shared one server with 300 connections there; with 1500 connections the failures were gone. In CI every fixture has its own container.

### Effectiveness of the tests

Ten changes to the production code in the clone, one at a time, each made at least one new or changed test fail: no check of the redirect target, no check of the port, host suffix without the dot, no common timeout, failures always counted, failures never counted once a cover exists, later result replaces the first, no exemption from the anti-CSRF header, no `Cross-Origin-Resource-Policy`, ID not checked.

### Layout check

- **The script is sound:** it uses the real Content Security Policy and the texts of the resource files, lets unexpected API requests and console errors fail, and measures scrolling, the card, and the gap. Limits: it detects clipping only horizontally, and it runs only in Chromium, as instructed.
- **Repeated** with a client published from `ffe785d`: all 12 combinations pass, exit code 0.
- **Screenshots looked at** (of the implementer): `phone-de-no-key-card`, `phone-en-stored-key-card`, `phone-de-overridden-key`, `desktop-de-stored-key`, `desktop-en-no-key`. The hint wraps inside the card, the two hints are distinguishable, and the language is right. The navigation across the full-page phone screenshots comes from how they are taken.
