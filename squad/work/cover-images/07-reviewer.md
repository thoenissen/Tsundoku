Role: reviewer
Commit: b690f26918a4090f0d11ee442179294985047736
Verdict: findings

Finding numbers continue after `05-plan-reviewer.md`. The production code is correct as far as reviewed; both blocking findings concern tests.

## #17

### Scope

Head `b690f26`, base `origin/main` `5096442`. Full review. The checkout and the diff match `06-implementer.md`.

### Findings

| # | Severity | Location | What goes wrong | Suggestion |
|---|---|---|---|---|
| 8 | blocking | `tests/Tsundoku.Server.Tests/Features/Covers/CoverImageDownloaderTests.cs`, `UnsuccessfulResponseIsReported` (redirect case); `src/Tsundoku.Server/Features/Covers/CoverExtensions.cs`, `AllowAutoRedirect = false` | The test claims that a redirect is not followed, but cannot fail. `FakeCoverServer.ConfigureClient` replaces the primary handler, which is the one that holds `AllowAutoRedirect = false` and would follow redirects. With `AllowAutoRedirect = true`, all 347 server tests that ran still pass. If the setting is lost, a redirect sent by AniList's image host makes the server request any other host, which the third criterion of #72 rules out. | Test the handler that `AddTsundokuCovers` registers, without the stub: for example, create it with `IHttpMessageHandlerFactory`, follow `InnerHandler` to the `SocketsHttpHandler` and assert `AllowAutoRedirect`. `OidcDiscoveryValidatorTests.RedirectIsNotFollowed` tests the registered client for the same reason. |
| 9 | blocking | `CoverImageDownloaderTests.OversizedImageIsRejected`; `CoverExtensions.cs`, `MaxResponseContentBufferSize` | Without `MaxResponseContentBufferSize`, all 347 server tests that ran still pass, because `CoverImageContent.Create` reports `TooLarge` after the whole body was read. The plan names this setting as the size limit of downloads. If it is lost, a response of any size up to the 2 GB default of `HttpClient` is loaded into memory before it is rejected. | Assert that the download stops at the limit, for example that the stub's body was not read to its end, or that the inner exception is the `HttpRequestException` of the limit. |
| 10 | note | `tests/Tsundoku.Server.Tests/Features/Covers/FakeCoverServer.cs`, `ReleaseResponses` | No test calls it; `HoldResponses` is only used by tests that end by timeout or cancellation. | Remove it and correct the comment of `HoldResponses`. |

### Previous findings

_N/A._

### Checked

- Criteria: covers are served from the database (`DownloadedCoverIsServed`, `UploadedCoverIsServed`); invalid types and oversized images are rejected for downloads and uploads.
- Upload: every row of the plan's answer table is implemented and tested, including the simultaneous upload. No path changes an existing row.
- Security: both endpoints inherit `RequireAuthorization`, and anonymous requests are tested. Only `GET` below the two cover paths is exempt from `X-CSRF`. The stored type comes from the signature.
- Notes 6 and 7 of `05-plan-reviewer.md` are implemented. The one listed deviation (`RestrictToSameOrigin`) is justified.
- `docs/concept.md` 6.2, 9 and 11, `docs/architecture.md` and `docs/operations.md` agree with the code.

### Follow-up candidates

None beyond those in `00-lead.md`.

## #72

### Scope

As for #17.

### Findings

_None._ Finding 8 also affects the third criterion of this issue, because its endpoint uses the same downloader.

### Previous findings

_N/A._

### Checked

- Criteria: the search returns paths of the app and `SecurityHeadersMiddleware` is unchanged; repeated and simultaneous requests cause one download; other addresses are rejected before any request; concept 8.1 describes serving and caching.
- Cache: a URL has at most one entry in the dictionary of downloads, the image is stored before the entry is removed, and a cancelled caller only ends its own wait. The shared download uses no token and no scoped service of the first request.
- The changed fixtures and assertions are the ones the plan lists; no test was weakened, skipped or deleted.

### Follow-up candidates

_None._

## Whole run

### Checks run

- `dotnet tool run reihitsu-format --check`: `0 of 220 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --no-build --filter "Category!=Integration"`: client 83 passed, server 224 passed, 0 failed

Docker is not available, so the integration tests did not run in the repository. In a copy outside it, with `PostgreSqlFixture` pointed at a temporary local PostgreSQL 16 server, all server tests except `Deployment` and `PostgreSqlContainerTests` passed: 347 passed, 0 failed. A first run had failures because the server refused connections (`too many clients already`); raising `max_connections` to 1000 resolved them. The fixture uses PostgreSQL 19, so CI remains authoritative.

Findings 8 and 9 were confirmed in the same copy, by changing one setting at a time and running the same tests (347 passed, 0 failed, both times). The copy and the server were removed.

### Notes

- No `TODO`, issue number, new package, migration, setting or environment variable in the change.
- The prompt carried no intended solution, suspected cause or hoped-for verdict.
