Role: implementer
Commit: 8defb64
Verdict: done

Commits: `bdc9064` (#119), `f7d1e6b` (#120), `8defb64` (#121). Notes 1, 2, 3, 4, 5 and 7 of `02-plan-reviewer.md` are applied.

## #119

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/Metadata/MetadataEndpoints.cs` | `GET /api/metadata/covers/{isbn}` and `PUT /api/metadata/covers/{isbn}/{id}`; shared helper for `404`/`502` | Show, store, no address of the client |
| `src/Tsundoku.Server/Features/Covers/CoverImageDownloader.cs` | Follows at most 3 redirects, only to `https`, default port, `archive.org` and subdomains; one token limits the whole download | Show, no address of the client |
| `src/Tsundoku.Server/Features/Covers/CoverExtensions.cs` | Comments; `AllowAutoRedirect` stays off | No address of the client |
| `src/Tsundoku.Server/Infrastructure/Api/ApiPaths.cs`, `AntiCsrfMiddleware.cs` | `GET` below `/api/metadata/covers` needs no anti-CSRF header; comments | Show |
| `src/Tsundoku.Shared/Features/Metadata/IsbnMetadataResponse.cs` | Remark names the endpoint (committed with #120) | Show |
| `docs/concept.md` 6.2, 8.2, 9, 11; `docs/architecture.md` Metadata, Covers | As planned; section 9 mentions the new way to store a cover (note 4) | English documentation |

`SecurityHeadersMiddleware` is unchanged.

### Deviations from the plan

- `MissingCoverIsReported` uses answers of Open Library for all cases instead of a DNB result, so it does not depend on #120. It has a fourth case: an unknown ISBN gives `404`.

### Tests

- Failed before the change, pass now: `CoverImageDownloaderTests.RedirectToArchiveIsFollowed`, `RelativeRedirectIsFollowed` (note 2), `RedirectLoopEnds`, `TimeoutIncludesRedirects` (note 1: 600 ms per request, 1 s for the download, stops at the second request); `ApiPathsTests.CoverImageRequestIsRecognized`; `MetadataEndpointsTests.InvalidIsbnIsRejected`, `StoringWithOtherIdentifierIsRejected`.
- Passed before the change as well, because no redirect was followed: `CoverImageDownloaderTests.RedirectToOtherAddressIsNotFollowed`.
- The encoded address as ISBN reaches the endpoints and gets `400`.
- New integration tests in `MetadataCoverApiTests`, all those the plan names. `CoverLoadsLikeAnImage` also asserts the literal `img-src 'self' data: blob:;` (note 3). They were written together with the endpoints and not run against the code before them.
- `FakeCoverServer` accepts a relative `Location` and can delay responses.

### Repairs

_N/A._

### Follow-up candidates

_None._

## #120

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Server/Features/Metadata/MetadataProviderChain.cs` | Continues after a result without a cover and takes only `CoverImageUrl` of a later result; `HasFailures` as planned | Cover address, other fields |
| `src/Tsundoku.Server/Features/Metadata/MetadataLookupResult.cs`, `MetadataLookupService.cs` | Comments only | |
| `src/Tsundoku.Shared/Features/Metadata/IsbnMetadataResponse.cs` | `record` instead of `class`; remarks on `Source` and `CoverImageUrl` | Other fields |
| `docs/concept.md` 8.2, `docs/architecture.md` Metadata | New rule for the order, the failures and the cache; the permanent failure of Google Books is named (note 5) | English documentation |

### Deviations from the plan

_None._ One additional test, see below.

### Tests

- Failed before the change, pass now: `MetadataProviderChainTests.MissingCoverIsTakenFromLaterProvider` (both sources), `MissingCoverKeepsResult`, `FailureWhileLookingForCoverKeepsResult`, and the additional `FailureBeforeResultIsReportedDespiteLaterCover`.
- `LaterProvidersAreNotAsked` now asserts that a result with a cover ends the chain, as planned.
- New integration tests: `MetadataLookupServiceTests.ResultWithoutCoverAfterFailureIsNotCached`, `MetadataCoverApiTests.GermanMangaHasCover`.
- New recording `open-library-9783551756367.json`, the unchanged body of the address the plan names.

### Repairs

_N/A._

### Follow-up candidates

_None_ beyond the one in `01-planner.md`.

## #121

### Changes

| File | What changed | Criterion |
|---|---|---|
| `src/Tsundoku.Client/Features/Settings/SystemSettingsPage.razor` | Hint below the state of the API key, always shown | Page shows the hint |
| `src/Tsundoku.Shared/Localization/SharedResources.resx`, `SharedResources.de.resx` | `SystemSettings.GoogleBooksApiKeyHint`; both say "Deutsche Nationalbibliothek" (note 7) | `en` and `de` |
| `docs/concept.md` 10 | Row of `/settings/system` | English documentation |

### Deviations from the plan

_None._

### Tests

`SystemSettingsPageTests.GoogleBooksHintIsShown` (no key, stored key, overridden key) and the changed `MissingValuesHaveNoHints` failed before the markup was added and pass now.

### Repairs

_N/A._

### Follow-up candidates

_None._ The layout check shows that a locked text field looks like an editable one; that is #106.

## Whole run

### Checks run

| Command | Result |
|---|---|
| `dotnet tool run reihitsu-format --check` | 0 of 605 files need formatting |
| `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test -c Release --no-build --filter "Category!=Integration"` | Server 491 passed, client 1172 passed, 0 failed |
| `dotnet test -c Release` without the filter, `PostgreSqlFixture` temporarily pointed at a local PostgreSQL 16 | Client 1172 passed; server 787 passed, 12 failed |

- Docker is not available. The 12 failures are all `DockerUnavailableException`: 11 in `ContainerImageTests` and `PostgreSqlContainerTests.ContainerExecutesQueries`. They only run in CI.
- All new integration tests passed in the local run. It used PostgreSQL 16 instead of the `postgres:19` of the fixture, and warnings were not treated as errors for it. The change of the fixture is reverted and was never committed.

### Layout check

Folder: `/tmp/claude-0/s/542746679879/scratchpad/layout-check` (`check.js`, `publish/`, `screenshots/`). Rerun: `node /tmp/claude-0/s/542746679879/scratchpad/layout-check/check.js`. The client was published from `8defb64`; after a change to the client, publish it again with `dotnet publish src/Tsundoku.Client -c Release -o <folder>/publish`.

`/settings/system` in Chromium, service workers blocked, with the Content Security Policy read from `SecurityHeadersMiddleware.cs`. All 12 combinations pass, exit code 0:

| | no key | stored key | overridden key |
|---|---|---|---|
| Phone 390x844, `en` | ok | ok | ok |
| Phone 390x844, `de` | ok | ok | ok |
| Desktop 1280x800, `en` | ok | ok | ok |
| Desktop 1280x800, `de` | ok | ok | ok |

- Checked by the script: no horizontal scrolling, hint inside the card and not clipped, 6 px between the two hints, exact texts of the resource file in the right order, language of the document, no resource key shown, no console or page error, no unexpected API request.
- Each combination has a full-page screenshot and one of the card (`*-card.png`), because the fixed navigation covers part of the full page on phones. Three of the 24 screenshots were looked at: `phone-de-stored-key`, `phone-de-stored-key-card` and `desktop-en-overridden-key`.
