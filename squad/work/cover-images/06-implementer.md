Role: implementer
Commit: b19af0d1287085b2cf1596d6228329cfefb7a617
Verdict: done

#17 is commit `1f4f129`, #72 is commit `b19af0d`.

## #17

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/Covers/CoverImageContent.cs`, `CoverImageException.cs`, `CoverImageError.cs` | Validation of size, declared type and signature; the stored type is the one of the signature. WebP needs `RIFF` and `WEBP` (note 7 of `05-plan-reviewer.md`) | Invalid types and oversized images are rejected |
| `Features/Covers/CoverImageDownloader.cs`, `CoverExtensions.cs` | Typed client: `https` only, no redirects, 5 MB, 30 seconds | Invalid types and oversized images are rejected |
| `Features/Covers/CoverImageService.cs`, `CoverUploadResult.cs` | `AddFromUrlAsync`, `UploadAsync`, `FindAsync` | Covers are served from the database |
| `Features/Covers/CoverEndpoints.cs` | `GET` and `PUT /api/covers/{id}` with the answers and headers of the plan | Both |
| `Program.cs`, `Infrastructure/Api/ApiExtensions.cs` | Registration and mapping | Covers are served from the database |
| `Infrastructure/Api/ApiPaths.cs`, `AntiCsrfMiddleware.cs` | `IsCoverImageRequest`; `GET` requests for covers need no `X-CSRF` | Covers are served from the database |
| `src/Tsundoku.Shared/Api/ApiHeaders.cs` | Comment names the exception (note 6 of `05-plan-reviewer.md`) | Documentation |
| `src/Tsundoku.Data/Entities/CoverImage.cs` | Comment states that stored data never changes; no model change | Documentation |
| `docs/concept.md` 6.2, 9, 11; `docs/architecture.md`; `docs/operations.md` | As planned | Documentation |

### Deviations from the plan

- `CoverEndpoints.RestrictToSameOrigin` is an additional helper that sets `Cross-Origin-Resource-Policy`; the endpoint of #72 uses it too.

### Tests

New: `CoverImageContentTests`, `CoverImageDownloaderTests`, `CoverEndpointsTests`, `CoverApiTests` (integration), `ApiPathsTests`, with the helpers `FakeCoverServer` and `CoverTestImages`. They cover the cases of the plan. `CoverImageContentTests` also rejects a `WAVE` RIFF file and a file that is only `RIFF`.

### Repairs

_N/A._

### Follow-up candidates

None beyond those in `00-lead.md`.

## #72

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/AniList/AniListCoverReference.cs` | Converts between AniList's address and the path of the app; accepts nothing else | URLs outside of AniList's covers are rejected |
| `Features/AniList/AniListMediaMapper.cs`, `src/Tsundoku.Shared/Features/AniList/AniListMediaResponse.cs` | `CoverImageUrl` is the path of the first recognized address; comment | Covers load without extending the Content Security Policy |
| `Features/AniList/AniListEndpoints.cs` | `GET /api/anilist/covers/{size}/{fileName}` | Same |
| `Infrastructure/Api/ApiPaths.cs` | The exception also covers `GET` below `/api/anilist/covers/` | Same |
| `Features/Covers/CoverImageCache.cs`, `CoverImageDownloader.cs`, `CoverExtensions.cs` | Memory cache of 50 MB and shared downloads | Single download |
| `docs/concept.md` 6.2, 8.1; `docs/architecture.md` | As planned, including the steps from `CoverImageUrl` to `AddFromUrlAsync` | The concept describes serving and caching |

### Deviations from the plan

_None._

### Tests

- New: `AniListCoverReferenceTests`, `AniListCoverEndpointTests`, `CoverImageCacheTests`, `CoverImageServiceTests`, `AniListClientTests.UnrecognizedCoverIsSkipped`, `AniListApiTests.SearchCoverLoadsLikeAnImage` and `AnonymousCoverRequestIsRejected` (both integration), more cases in `ApiPathsTests`.
- Changed as planned: the cover addresses in `FakeAniListServer.SearchResult`, the expected `CoverImageUrl` in `SearchReturnsMappedResults`, and `AddTsundokuCovers()` in `AniListEndpointsTests`.

### Repairs

_N/A._

### Follow-up candidates

_None._

## Whole run

### Checks run

On the committed tree:

- `dotnet tool run reihitsu-format --force -- <changed paths>`: `Formatted 0 of 17 file(s).`
- `dotnet tool run reihitsu-format --check`: `0 of 220 file(s) need formatting.`
- `dotnet build -c Release --no-incremental`: 0 warnings, 0 errors
- `dotnet test -c Release --filter "Category!=Integration"`: client 83 passed, server 224 passed, 0 failed

Docker is not available, so the integration tests did not run on the committed tree. They ran against a substitute: `PostgreSqlFixture` was changed temporarily to use a local PostgreSQL 16 server and restored before the commits. With it, all server tests except `Deployment` and `PostgreSqlContainerTests`, which need Docker themselves, passed: 347 passed, 0 failed. The fixture normally uses PostgreSQL 19, so CI remains the authoritative run.

### Did the tests fail without the change?

The tests were written before the production code of each issue, but not run in between, because they do not compile without the new types. Instead, single parts of the finished code were broken one at a time; each time at least one test failed:

| Broken part | Failing tests |
|---|---|
| `WEBP` not checked | `CoverImageContentTests.OtherTypeIsRejected` |
| Images not kept in the cache | `RepeatedRequestsDownloadOnce`, `SimultaneousRequestsShareDownload`, `SeriesCoverIsTakenFromCache` |
| Primary key conflict not handled | `SimultaneousUploadsStoreOneImage` |
| Tombstone treated like a stored cover | `UploadDoesNotRestoreDeletedCover` |
| No exception from the anti-CSRF header | `DownloadedCoverIsServed`, `SearchCoverLoadsLikeAnImage` and 6 more |
| Body read only up to the limit | `CoverEndpointsTests.OversizedUploadIsRejected` (one of two cases) |
| Other `Cross-Origin-Resource-Policy` | `DownloadedCoverIsServed`, `CoverIsServed` |

### Notes

- The prompt carried no intended solution, suspected cause or hoped-for verdict.
