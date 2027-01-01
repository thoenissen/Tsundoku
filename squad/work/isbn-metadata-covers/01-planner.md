Role: planner
Commit: 5494c1a
Verdict: plan ready

Implementation order: #119, #120, #121, then `## Whole run`.

## #119

### Goal

The cover the metadata lookup finds for an ISBN can be shown by the app and stored as the cover of a volume. Until now the response only carries an address at the source, which the browser must not load. The pages that use this (preview, taking the cover over) follow with #37.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| The cover of an ISBN resolved via Open Library can be shown in the app without loosening the Content Security Policy | `GET /api/metadata/covers/{isbn}` serves the image from the app's own host, exempt from the anti-CSRF header like the other covers, because an `<img>` cannot send it; the downloader follows the redirects of Open Library to `archive.org`; `SecurityHeadersMiddleware` stays unchanged | `MetadataCoverApiTests.CoverLoadsLikeAnImage` (integration), `CoverImageDownloaderTests.RedirectToArchiveIsFollowed`, `ApiPathsTests.CoverImageRequestIsRecognized` |
| The cover can be stored for a volume | `PUT /api/metadata/covers/{isbn}/{id}` stores the image, the existing `SetVolumeCoverCommand` assigns it | `MetadataCoverApiTests.VolumeGetsCoverOfLookup` (integration) |
| A client cannot make the server download an address of its choice | Both endpoints accept only a valid ISBN-13 and, for storing, an ID; the address comes from `MetadataLookupService`; redirects only lead to `archive.org` and its subdomains over `https` | `MetadataCoverApiTests.AddressOfClientIsIgnored` (integration), `MetadataEndpointsTests.InvalidIsbnIsRejected` (extended), `CoverImageDownloaderTests.RedirectToOtherAddressIsNotFollowed` |
| English; formatter, build, tests | See `## Whole run` | Reviewer's final run |

### Approach

**Endpoints, `src/Tsundoku.Server/Features/Metadata/MetadataEndpoints.cs`** (modeled on `GetCoverAsync` and `StoreCoverAsync` in `Features/AniList/AniListEndpoints.cs`):

- `GET /api/metadata/covers/{isbn}`: `400` for an invalid ISBN; otherwise `MetadataLookupService.FindAsync`. With a `CoverImageUrl`, `CoverImageDownloader.DownloadAsync` and answer `200` with `CoverEndpoints.RestrictToSameOrigin` and `Cache-Control: private, max-age=86400`. A `CoverImageException` gives `502`.
- `PUT /api/metadata/covers/{isbn}/{id:guid}` without a body: `400` for an invalid ISBN or an ID that is no UUID v7 (`CoverEndpoints.IsValidIdentifier`), both checked before the lookup; then the lookup, `CoverImageService.StoreFromUrlAsync` and `CoverEndpoints.CreateStoreResponse` (`201`, `204`, `409`); `502` for a `CoverImageException`.
- No cover address (no metadata, or metadata without a cover): `502` if `HasFailures`, otherwise `404`. This is the rule `FindByIsbnAsync` already applies, so share it in one private helper. No error response carries cache headers.
- One day in the browser cache instead of the 30 days of AniList: the cover behind an ISBN can come from another source as soon as the cached metadata expire, and the preview is only needed while a volume is being assigned.

**Path, `Infrastructure/Api/ApiPaths.cs`:** new constant `MetadataCovers = Prefix + "/metadata/covers"`; `IsCoverImageRequest` also accepts `GET` below it. A path `/metadata/isbn/{isbn}/cover` is not used, because the exemption works by prefix and must not include the lookup itself. Update the XML comments there and in `AntiCsrfMiddleware`: these requests change no data of the collection, but the lookup behind a cover can write the metadata cache.

**Redirects, `Features/Covers/CoverImageDownloader.cs`:** decision: follow them in the downloader itself, restricted to known targets. `AllowAutoRedirect` stays `false`, because the automatic handling would follow a redirect to any host, also one only the server can reach.

- On `301`, `302`, `303`, `307` and `308` with a `Location`, resolve it against the current URL. Follow it only if it is `https` on the default port and its host is `archive.org` or ends with `.archive.org` (ordinal, with the leading dot). Anything else, or more than 3 redirects, is a `CoverImageException` with `DownloadFailed`.
- The observed chain has two redirects and a host that varies per item (requested on 2027-01-01 for ISBN 9783551756367, ends with a 330x500 JPEG of 95 KB):
  1. `https://covers.openlibrary.org/b/isbn/9783551756367-L.jpg`
  2. `https://archive.org/download/l_covers_0013/l_covers_0013_12.zip/0013122862-L.jpg`
  3. `https://ia601909.us.archive.org/view_archive.php?archive=/31/items/l_covers_0013/l_covers_0013_12.zip&file=0013122862-L.jpg`
- `HttpClient.Timeout` applies per request. So that `DownloadTimeoutSeconds` keeps limiting the whole download, pass the token of one `CancellationTokenSource` created with `_client.Timeout` to every request and to reading the body. The existing `catch (OperationCanceledException)` already turns this into `DownloadFailed`.
- Cache key and stored `CoverImage.Source` stay the original URL. The size limit and the validation of the final response are unchanged.
- Dispose the response of every redirect. Update the remarks of `CoverImageDownloader` and of `CoverExtensions.AddTsundokuCovers`, which say that redirects are not followed.

**Response contract:** `IsbnMetadataResponse.CoverImageUrl` stays the address at the source, because the response is also what the cache stores and what the server downloads from. Its XML remark names the endpoint the app uses instead: `/api/metadata/covers/{isbn}`, if the value is set.

No client code: nothing would call it before #37.

### Data and migrations

_None._ `CoverImage` and `MetadataCacheEntry` already hold everything.

### Localization and configuration

_None._

### Concept and documentation

- `docs/concept.md` 8.2: both endpoints with their answers; the server takes the address from its own lookup; redirects are only followed to `archive.org` and its subdomains, at most 3; the browser may keep the image for one day. Replace the sentence that the browser cannot load the cover address by the reference to the endpoint.
- `docs/concept.md` 6.2: next to the paragraph about AniList covers, add that the cover of the metadata lookup is stored in the same way with `PUT /api/metadata/covers/{isbn}/{id}` and assigned to a volume with `SetVolumeCover`, with the same rules for the ID.
- `docs/concept.md` 11, Anti-CSRF: "the requests change no stored data" becomes: no data of the collection, at most the cache of the metadata lookup.
- `docs/architecture.md`, Covers, Download: redirects as decided above and why `AllowAutoRedirect` stays off. Metadata: a short item about the two cover endpoints.

### Tests

All in `tests/Tsundoku.Server.Tests`.

- `Features/Covers/CoverImageDownloaderTests` (without a database):
  - `RedirectToArchiveIsFollowed`: the three addresses above; the image is returned and `FakeCoverServer.Requests` holds them in this order. Write it first; it fails today.
  - `RedirectToOtherAddressIsNotFollowed` (theory): `https://example.com/other.jpg`, `http://archive.org/a.jpg`, `https://archive.org:8443/a.jpg`, `https://notarchive.org/a.jpg`, `https://archive.org.example.com/a.jpg`, `https://127.0.0.1/a.jpg`; `DownloadFailed` and a single request.
  - `RedirectLoopEnds`: an address on `archive.org` that redirects to itself gives `DownloadFailed` after 4 requests.
  - `RedirectIsNotFollowed` (inspects the handler) stays as it is apart from its comment: the handler must still not follow redirects on its own. `UnsuccessfulResponseIsReported` stays unchanged.
- `Infrastructure/Api/ApiPathsTests.CoverImageRequestIsRecognized`: add `GET /api/metadata/covers/9783551756367` (true), the same with `PUT` (false), `GET /api/metadata/covers` (false), `GET /api/metadata/isbn/9783551756367` (false).
- `Features/Metadata/MetadataEndpointsTests` (without a database; also register `AddTsundokuCovers` and `FakeCoverServer.ConfigureClient`):
  - `InvalidIsbnIsRejected`: also for `GET` and `PUT` of the cover, with an encoded address (`https:%2F%2Fexample.com%2Fa.jpg`) as additional value; no source and no cover server is asked. Routing may answer the encoded address with `404` before the endpoint; then assert that status for this value, the missing requests are what counts.
  - `StoringWithOtherIdentifierIsRejected`: a UUID v4 gives `400`, nothing is asked.
- `Features/Metadata/MetadataCoverApiTests` (new, `Category=Integration`, whole application with `FakeMetadataServer` and `FakeCoverServer`, structure as in `AniListApiTests`):
  - `CoverLoadsLikeAnImage`: ISBN resolved via Open Library (recording `open-library-9781974700523.json`), signed in, without the anti-CSRF header, cover server redirecting to `archive.org`; asserts status, data, media type, `Cross-Origin-Resource-Policy`, `Cache-Control`, and that the `Content-Security-Policy` header equals `SecurityHeadersMiddleware.ContentSecurityPolicy`.
  - `VolumeGetsCoverOfLookup`: load the cover, store it (`201`, `Location` `/api/covers/{id}`), send series, edition, volume and `SetVolumeCoverCommand`; the change feed shows the `CoverImageId` at the volume, `GET /api/covers/{id}` returns the data, `Source` is the address at Open Library, and the cover server was asked only once per address.
  - `StoringCoverAgainIsHarmless`: `201`, then `204`, one row.
  - `AddressOfClientIsIgnored`: `GET` with `?url=https://example.com/a.jpg` and `PUT` with the same query and a JSON body naming that address; only addresses of the lookup are requested.
  - `MissingCoverIsReported` (theory): metadata without a cover gives `404`; no cover and a failed source gives `502`; an address whose download fails gives `502`; none of them has cache headers and nothing is stored.
  - `CoverRequiresUser`: anonymous `GET` and `PUT` give `401`; a signed-in `PUT` without the anti-CSRF header gives `400`; no source is asked.

### Out of scope

- Any page that shows or takes over the cover: #37, as the maintainer stated in `00-lead.md`.
- Covers for ISBNs resolved via the DNB: #120.

### Open questions

_None._

### Notes

- The label `client` of the issue does not match its scope, which names two endpoints. The criterion "can be shown in the app" is met by an address an `<img>` of the app can load.
- A result that is not cached (a provider failed, see #33) makes each cover request run the lookup again, up to 30 seconds. That follows from the existing caching rule and is accepted: it only happens while a source is down.

### Revision

_N/A._

### Follow-up candidates

_None._

## #120

### Goal

German volumes get a cover address although the DNB has no covers: if the first result has none, the lookup asks the remaining sources for it. All other values stay those of the first result.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| A German ISBN resolved via the DNB has a cover address when Open Library or Google Books has a cover | `MetadataProviderChain` continues after a result without a cover and takes only the address of a later result | `MetadataProviderChainTests.MissingCoverIsTakenFromLaterProvider` for both sources; `MetadataCoverApiTests.GermanMangaHasCover` (integration) |
| The other fields still come from the DNB | Only `CoverImageUrl` is copied; `Source` stays `Dnb` | Same tests compare every other value with the result of the DNB alone |
| Scope: a missing cover or a failure while looking for it does not affect the result | Exceptions of the later providers are handled as before; the first result is returned | `MetadataProviderChainTests.MissingCoverKeepsResult`, `FailureWhileLookingForCoverKeepsResult` |
| English; formatter, build, tests | See `## Whole run` | Reviewer's final run |

### Approach

**`Features/Metadata/MetadataProviderChain.cs`:** keep the single loop over the providers.

- The first result is kept as the result. If it has a cover address, the chain ends as today.
- Otherwise the following providers are asked with the same `FindAsync`. The first one with a `CoverImageUrl` completes the result, and the chain ends. Their other values are ignored.
- `HasFailures` is true if a provider failed before the first result (as today), or if no cover was found and a provider failed while looking for it. Once a cover was found, a failure during that search no longer counts, because another lookup could not return a better result. The warning is logged in every case; the cancellation of the caller still ends the lookup.
- Consequence for the cache, without a change in `MetadataLookupService`: a result whose cover search failed is returned but not cached, so the next lookup tries again. A result for which no source has a cover is cached for 30 days like any other.
- The sources are asked in the order of 8.2, one after another. No parallel requests and no separate "cover only" method in `IMetadataProvider`: the providers have to send the same request anyway, and the limit of 30 seconds for the whole lookup stays valid.

**`src/Tsundoku.Shared/Features/Metadata/IsbnMetadataResponse.cs`:** `sealed class` becomes `sealed record`, like the other DTOs in `Shared`, so that the chain can copy the result `with` another `CoverImageUrl`. The JSON stays the same. Its remarks on `CoverImageUrl` and `Source` state that the cover can come from another source than `Source`.

Update the summaries and remarks of `MetadataProviderChain`, `MetadataLookupResult.HasFailures` and `MetadataLookupService.FindAsync`, which describe the first result as the end.

### Data and migrations

_None._

### Localization and configuration

_None._

### Concept and documentation

- `docs/concept.md` 8.2: replace "until one returns a result" by the new rule: the first result determines all values; if it has no cover, the following providers are only asked for the cover; a missing cover or a failure meanwhile does not change the result. In the list, the DNB entry keeps "without covers". In the paragraph about the cache, add that a result without a cover is not cached if a provider failed while looking for it.
- `docs/architecture.md`, Metadata: the same in the items about failures and about the order; the limit of 30 seconds stays, but is now also reached for results of the DNB.

### Tests

All in `tests/Tsundoku.Server.Tests/Features/Metadata`.

- New recording `Recordings/open-library-9783551756367.json`: the unchanged body of `https://openlibrary.org/isbn/9783551756367.json` (follow redirects). The host is reachable from this environment but resets some connections; repeat the request. The edition has `"covers": [13122862]`, the title "ONE PIECE 26" and the publisher "Carlsen Verlag GmbH", so a mix-up with the values of the DNB is visible.
- `MetadataProviderChainTests`:
  - `MissingCoverIsTakenFromLaterProvider`, first (fails today): DNB recording `dnb-9783551756367.xml` with the new recording of Open Library gives `https://covers.openlibrary.org/b/isbn/9783551756367-L.jpg`. Second case with Google Books, whose answer names this ISBN and has a thumbnail; Open Library is then not asked. In both cases every other value equals the result of `DnbMetadataProvider` alone, and `HasFailures` is false.
  - `MissingCoverKeepsResult`: no later source has a cover (unknown ISBN, or an edition without a cover); the result of the DNB is returned, `HasFailures` is false.
  - `FailureWhileLookingForCoverKeepsResult`: Open Library answers `503`, and Google Books knows no cover; the result of the DNB is returned, `HasFailures` is true, one warning. Second case: Google Books fails and Open Library has the cover; cover set, `HasFailures` false, one warning.
  - `LaterProvidersAreNotAsked` changes, because it asserts the rule this issue replaces: a result of Google Books with a cover ends the chain, Open Library is not asked. This adapts a test to a changed rule and does not weaken it; the new tests cover the DNB case.
- `MetadataLookupServiceTests` (integration): `ResultWithoutCoverAfterFailureIsNotCached`: DNB result, Open Library `503`, no entry; then Open Library knows the cover, and the next lookup returns and caches it with the values of the DNB. Existing tests stay valid: their stubs answer the cover search with "unknown", which is no failure.
- `MetadataCoverApiTests.GermanMangaHasCover` (integration): `GET /api/metadata/isbn/9783551756367` returns source `Dnb`, series "One piece" and the cover address; `GET /api/metadata/covers/9783551756367` returns the image.

### Out of scope

- Comparing the covers of several sources. The issue asks for the cover of a later source, and 8.2 defines their order.

### Open questions

_None._

### Notes

- Entries cached before this change have no cover until they expire after at most 30 days. A migration for them is not planned: the lookup was merged directly before this run, and no version has been released (#50 is open).
- A lookup that ended with the DNB now takes as long as the sources asked for the cover need, each at most 10 seconds.

### Revision

_N/A._

### Follow-up candidates

- **Prefer the larger cover.** With an API key, Google Books is asked before Open Library, and its `thumbnail` is small: a sample of `books.google.com/books/content?...&zoom=1` was 128x198 pixels, the `-L` image of Open Library for ISBN 9783551756367 is 330x500. A volume both sources have thus gets the smaller cover. This already applies to English ISBNs today (`GoogleBooksMetadataProvider.CreateCoverUrl`).

## #121

### Goal

The administrator sees at the field for the Google Books API key that Google Books only returns results with a key, and that the metadata lookup works without one through the other sources.

### Acceptance criteria

| Criterion | Met by | Test |
|---|---|---|
| The system settings page shows the hint | Additional `form__hint` in the field of the API key | `SystemSettingsPageTests.GoogleBooksHintIsShown` |
| The text exists in `en` and `de` | New key in both resource files | The existing test that compares the keys of both languages; layout check in both languages |
| English; formatter, build, tests | See `## Whole run` | Reviewer's final run |

### Approach

`src/Tsundoku.Client/Features/Settings/SystemSettingsPage.razor`: in the `form__field` of `system-settings-google-books-api-key`, add `<small id="system-settings-google-books-hint" class="form__hint">` after the existing `if`/`else if` block.

- It is always shown, also with a stored or an overridden key. The criterion names no condition, and the text is also what an administrator needs to know before removing the key.
- It comes after the state of the field ("A value is stored ..."), so that the state stays directly below the input.
- The label "API key (optional)" stays: the key is still optional.
- No change to the code-behind and none to the CSS, unless the layout check shows a defect.

### Data and migrations

_None._

### Localization and configuration

New key `SystemSettings.GoogleBooksApiKeyHint`, next to `SystemSettings.GoogleBooksApiKey` in `src/Tsundoku.Shared/Localization`:

- `SharedResources.resx`: "Google Books only returns results with an API key. Without one, the metadata lookup still works through the German National Library and Open Library."
- `SharedResources.de.resx`: "Google Books liefert nur mit einem API-Schlüssel Ergebnisse. Ohne ihn funktioniert die Metadatensuche weiterhin über die Deutsche Nationalbibliothek und Open Library."

### Concept and documentation

- `docs/concept.md` 10, row `/settings/system`: the Google Books API key with a hint that Google Books only returns results with one.
- `docs/operations.md` already says this; no change.

### Tests

`tests/Tsundoku.Client.Tests/Features/Settings/SystemSettingsPageTests`:

- `GoogleBooksHintIsShown` (theory, first): no key, stored key, overridden key; the hint is part of the field of the API key with the English text.
- `MissingValuesHaveNoHints`: the assertion for the API key changes from no hint to only the new hint; the ones for client ID and secret stay. The comment says that there is no hint about a stored value.
- `CurrentValuesAreShown` and `OverriddenSettingIsLocked` stay unchanged: `GetHint` returns the first hint of a field, which is still the state.

### Out of scope

- Linking hints to their fields for screen readers: #107.

### Open questions

_None._

### Notes

_None._

### Revision

_N/A._

### Follow-up candidates

_None._

## Whole run

### Layout check

A step of the implementer after the code is complete; the reviewer verifies it. `/settings/system` is the only page this run changes.

- Publish `src/Tsundoku.Client` to a folder outside the repository and serve its `wwwroot` with a small static server that falls back to `index.html` and sends the Content Security Policy of `SecurityHeadersMiddleware`.
- Open it with Playwright in Chromium (`/opt/node22/bin/playwright`, browsers in `/opt/pw-browsers`), service workers blocked, and answer all `/api/**` requests from the script with the DTO shapes of `Tsundoku.Shared`. Let an unexpected API request fail the script.
- Matrix: phone (390x844) and desktop (1280x800), `en` and `de` (both browser locale and the culture of the stubbed user), and the states no key, stored key, overridden key: 12 screenshots.
- Check per screenshot: no horizontal scrolling (`scrollWidth <= clientWidth` of the document), hint completely inside the card, the two hints of a field distinguishable, text in the right language, no resource key shown, no error in the console.
- Script and screenshots stay outside the repository. The handover lists the matrix with its results and the path of the screenshots.

### Commands

- `dotnet tool run reihitsu-format --force -- <changed paths>`, then `dotnet build -c Release`, `dotnet test -c Release --filter "Category!=Integration"`, `dotnet tool run reihitsu-format --check`.
- Docker is not available (`docker info` fails), so the integration tests named above run in CI only, and most of the cover endpoints is only covered there. PostgreSQL 16 is installed (`/usr/lib/postgresql/16/bin`). The implementer should try the new integration tests against a local instance by changing `PostgreSqlFixture` temporarily, without committing that change, and state in the handover whether this was possible. The fixture uses `postgres:19`, so a failure can also be caused by the version.
- No migration: the unit test that compares model and migrations has to stay green.

### External hosts

Checked from this environment on 2027-01-01: `covers.openlibrary.org`, `archive.org` and `books.google.com` are reachable, `openlibrary.org` resets some connections, `www.googleapis.com` answers `429` without a key, as #121 states. Tests must not use any of them.
