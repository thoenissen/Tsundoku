using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Infrastructure.Hosting;
using Tsundoku.Server.Tests.Features.Covers;
using Tsundoku.Server.Tests.Features.Sync;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the covers of the metadata lookup within the whole application
/// </summary>
[Trait("Category", "Integration")]
public sealed class MetadataCoverApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// ISBN Open Library knows, and Google Books only if a test says so
    /// </summary>
    private const string Isbn = "9781974700523";

    /// <summary>
    /// Path of the application that serves the cover
    /// </summary>
    private const string CoverPath = $"/api/metadata/covers/{Isbn}";

    /// <summary>
    /// Address of the cover at Open Library
    /// </summary>
    private const string CoverUrl = $"https://covers.openlibrary.org/b/isbn/{Isbn}-L.jpg";

    /// <summary>
    /// Address of the smaller cover at Google Books
    /// </summary>
    private const string SmallerCoverUrl = "https://books.google.com/books/content?id=abc&zoom=1";

    /// <summary>
    /// Address in the archive Open Library redirects to
    /// </summary>
    private const string ArchiveUrl = "https://archive.org/download/covers/cover.jpg";

    /// <summary>
    /// Address a client tries to let the server download
    /// </summary>
    private const string ForeignUrl = "https://example.com/a.jpg";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// OpenID Connect provider configured for the server
    /// </summary>
    private readonly FakeOidcProvider _provider = new();

    /// <summary>
    /// Stubbed sources
    /// </summary>
    private readonly FakeMetadataServer _server = new();

    /// <summary>
    /// Stubbed servers of the covers
    /// </summary>
    private readonly FakeCoverServer _coverServer = new();

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataCoverApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public MetadataCoverApiTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The cover loads like an image element requests it: from the application, without the anti-CSRF header and with the strict Content Security Policy
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverLoadsLikeAnImage()
    {
        var data = RespondWithCover();

        using (var client = await CreateSignedInClientAsync(false))
        {
            using (var response = await client.GetAsync(CoverPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal(data, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
                Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
                Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Resource-Policy")));
                Assert.True(response.Headers.CacheControl?.Private);
                Assert.Equal(TimeSpan.FromDays(1), response.Headers.CacheControl?.MaxAge);

                var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));

                Assert.Equal(SecurityHeadersMiddleware.ContentSecurityPolicy, policy);
                Assert.Contains("img-src 'self' data: blob:;", policy, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// The cover shown before is stored without another download, and a volume can refer to it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeGetsCoverOfLookup()
    {
        var data = RespondWithCover();
        var coverId = Guid.CreateVersion7();

        using (var client = await CreateSignedInClientAsync())
        {
            Assert.Equal(data, await client.GetByteArrayAsync(CoverPath, TestContext.Current.CancellationToken));

            using (var response = await client.PutAsync($"{CoverPath}/{coverId}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                Assert.Equal($"/api/covers/{coverId}", response.Headers.Location?.ToString());
            }

            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId, isbn: Isbn);
            var request = new SyncCommandsRequest
                          {
                              Commands = [series, edition, volume, SyncCommandFactory.SetCover(volume.EntityId, 1, coverId)]
                          };

            using (var response = await client.PostAsJsonAsync("/api/sync/commands", request, TestContext.Current.CancellationToken))
            {
                var results = await response.Content.ReadFromJsonAsync<SyncCommandsResponse>(TestContext.Current.CancellationToken);

                Assert.NotNull(results);
                Assert.Equal(4, results.Results.Count);
                Assert.All(results.Results, result => Assert.Equal(SyncCommandStatus.Applied, result.Status));
            }

            var changes = await client.GetFromJsonAsync<SyncChangesResponse>("/api/sync/changes", TestContext.Current.CancellationToken);

            Assert.NotNull(changes);
            Assert.Equal(coverId, Assert.Single(changes.Volumes).CoverImageId);
            Assert.Equal(data, await client.GetByteArrayAsync($"/api/covers/{coverId}", TestContext.Current.CancellationToken));
        }

        Assert.Equal(CoverUrl, Assert.Single(await GetStoredCoversAsync()).Source);
        Assert.Equal([CoverUrl, ArchiveUrl], _coverServer.Requests);
    }

    /// <summary>
    /// A German manga is resolved by the DNB, and its cover comes from Open Library
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task GermanMangaHasCover()
    {
        const string germanIsbn = "9783551756367";
        const string germanCoverUrl = $"https://covers.openlibrary.org/b/isbn/{germanIsbn}-L.jpg";

        var data = CoverTestImages.CreateJpeg();

        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{germanIsbn}.xml");
        _server.RespondRecording(MetadataSource.OpenLibrary, $"open-library-{germanIsbn}.json");
        _coverServer.Respond(germanCoverUrl, "image/jpeg", data);

        using (var client = await CreateSignedInClientAsync())
        {
            var result = await client.GetFromJsonAsync<JsonElement>($"/api/metadata/isbn/{germanIsbn}", TestContext.Current.CancellationToken);

            Assert.Equal("Dnb", result.GetProperty("source").GetString());
            Assert.Equal("One piece", result.GetProperty("seriesTitle").GetString());
            Assert.Equal(germanCoverUrl, result.GetProperty("coverImageUrl").GetString());
            Assert.Equal(data, await client.GetByteArrayAsync($"/api/metadata/covers/{germanIsbn}", TestContext.Current.CancellationToken));
        }
    }

    /// <summary>
    /// Repeating the request, for example because the response was lost, stores the cover only once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoringCoverAgainIsHarmless()
    {
        var coverId = Guid.CreateVersion7();

        RespondWithCover();

        using (var client = await CreateSignedInClientAsync())
        {
            foreach (var expected in new[] { HttpStatusCode.Created, HttpStatusCode.NoContent })
            {
                using (var response = await client.PutAsync($"{CoverPath}/{coverId}", null, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(expected, response.StatusCode);
                }
            }
        }

        Assert.Equal(coverId, Assert.Single(await GetStoredCoversAsync()).Id);
    }

    /// <summary>
    /// An address sent by the client is ignored, so the server only downloads the cover of its own lookup
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddressOfClientIsIgnored()
    {
        var query = $"?url={Uri.EscapeDataString(ForeignUrl)}";
        var data = RespondWithCover();

        _coverServer.Respond(ForeignUrl, "image/jpeg", CoverTestImages.CreateJpeg(filler: 2));

        using (var client = await CreateSignedInClientAsync())
        {
            Assert.Equal(data, await client.GetByteArrayAsync($"{CoverPath}{query}", TestContext.Current.CancellationToken));

            using (var response = await client.PutAsJsonAsync($"{CoverPath}/{Guid.CreateVersion7()}{query}",
                                                              new
                                                              {
                                                                  url = ForeignUrl,
                                                                  coverImageUrl = ForeignUrl
                                                              },
                                                              TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }
        }

        Assert.Equal(data, Assert.Single(await GetStoredCoversAsync()).Data);
        Assert.Equal([CoverUrl, ArchiveUrl], _coverServer.Requests);
    }

    /// <summary>
    /// A missing cover is not found, while a failed source and a failed download are reported; browsers do not keep any of these answers
    /// </summary>
    /// <param name="statusCode">Status code of Open Library</param>
    /// <param name="body">Body of Open Library</param>
    /// <param name="expected">Expected status code of the endpoints</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404, "", HttpStatusCode.NotFound)]
    [InlineData(200, """{ "title": "Demon slayer" }""", HttpStatusCode.NotFound)]
    [InlineData(503, "", HttpStatusCode.BadGateway)]
    [InlineData(200, """{ "title": "Demon slayer", "covers": [1] }""", HttpStatusCode.BadGateway)]
    public async Task MissingCoverIsReported(int statusCode, string body, HttpStatusCode expected)
    {
        _server.Respond(MetadataSource.OpenLibrary, statusCode, body);

        using (var client = await CreateSignedInClientAsync())
        {
            using (var response = await client.GetAsync(CoverPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(expected, response.StatusCode);
                Assert.Null(response.Headers.CacheControl);
            }

            using (var response = await client.PutAsync($"{CoverPath}/{Guid.CreateVersion7()}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(expected, response.StatusCode);
                Assert.Null(response.Headers.CacheControl);
            }
        }

        Assert.Empty(await GetStoredCoversAsync());
    }

    /// <summary>
    /// If the larger cover cannot be downloaded or is no valid image, the smaller one of Google Books is shown and stored with its own address
    /// </summary>
    /// <param name="statusCode">Status code of the larger cover, where 200 comes without a valid image, or <see langword="null"/> if the connection fails</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404)]
    [InlineData(503)]
    [InlineData(200)]
    [InlineData(null)]
    public async Task SmallerCoverReplacesUnavailableOne(int? statusCode)
    {
        var data = RespondWithSmallerCover();
        var coverId = Guid.CreateVersion7();

        switch (statusCode)
        {
            case null:
                {
                    _coverServer.FailConnection(CoverUrl);
                }
                break;

            case 200:
                {
                    _coverServer.Respond(CoverUrl, "image/jpeg", "no image"u8.ToArray());
                }
                break;

            default:
                {
                    _coverServer.RespondStatus(CoverUrl, (HttpStatusCode)statusCode);
                }
                break;
        }

        using (var client = await CreateSignedInClientAsync())
        {
            using (var response = await client.GetAsync(CoverPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal(data, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
                Assert.True(response.Headers.CacheControl?.Private);
                Assert.Equal(TimeSpan.FromDays(1), response.Headers.CacheControl?.MaxAge);
            }

            using (var response = await client.PutAsync($"{CoverPath}/{coverId}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }
        }

        var cover = Assert.Single(await GetStoredCoversAsync());

        Assert.Equal((coverId, SmallerCoverUrl), (cover.Id, cover.Source));
        Assert.Equal(data, cover.Data);

        // Only the image that was downloaded is kept in memory, so the larger one gets another chance.
        Assert.Equal([CoverUrl, SmallerCoverUrl, CoverUrl], _coverServer.Requests);
    }

    /// <summary>
    /// As long as the larger cover can be downloaded, the smaller one is never requested
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SmallerCoverIsNotLoadedNeedlessly()
    {
        RespondWithSmallerCover();

        var data = RespondWithCover();

        using (var client = await CreateSignedInClientAsync())
        {
            Assert.Equal(data, await client.GetByteArrayAsync(CoverPath, TestContext.Current.CancellationToken));

            using (var response = await client.PutAsync($"{CoverPath}/{Guid.CreateVersion7()}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }
        }

        var cover = Assert.Single(await GetStoredCoversAsync());

        Assert.Equal(CoverUrl, cover.Source);
        Assert.Equal(data, cover.Data);
        Assert.Equal([CoverUrl, ArchiveUrl], _coverServer.Requests);
    }

    /// <summary>
    /// If neither cover can be downloaded, the failure is reported, no browser keeps the answer, and nothing is stored
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnavailableCoversAreReported()
    {
        RespondWithSmallerCover();

        _coverServer.RespondStatus(CoverUrl, HttpStatusCode.NotFound);
        _coverServer.RespondStatus(SmallerCoverUrl, HttpStatusCode.ServiceUnavailable);

        using (var client = await CreateSignedInClientAsync())
        {
            using (var response = await client.GetAsync(CoverPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
                Assert.Null(response.Headers.CacheControl);
            }

            using (var response = await client.PutAsync($"{CoverPath}/{Guid.CreateVersion7()}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
                Assert.Null(response.Headers.CacheControl);
            }
        }

        Assert.Equal([CoverUrl, SmallerCoverUrl, CoverUrl, SmallerCoverUrl], _coverServer.Requests);
        Assert.Empty(await GetStoredCoversAsync());
    }

    /// <summary>
    /// Loading and storing a cover require a signed-in user, and storing it also the anti-CSRF header
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverRequiresUser()
    {
        var storePath = $"{CoverPath}/{Guid.CreateVersion7()}";

        using (var client = CreateClient())
        {
            using (var response = await client.GetAsync(CoverPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }

            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Put, storePath))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                }
            }
        }

        using (var client = await CreateSignedInClientAsync(false))
        {
            using (var response = await client.PutAsync(storePath, null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }

        Assert.All(Enum.GetValues<MetadataSource>(), source => Assert.Empty(_server.GetRequests(source)));
        Assert.Empty(_coverServer.Requests);
    }

    /// <summary>
    /// Lets Open Library know the ISBN and redirect to its cover in the archive
    /// </summary>
    /// <returns>The image</returns>
    private byte[] RespondWithCover()
    {
        var data = CoverTestImages.CreateJpeg();

        _server.RespondRecording(MetadataSource.OpenLibrary, $"open-library-{Isbn}.json");
        _coverServer.RespondStatus(CoverUrl, HttpStatusCode.Redirect, ArchiveUrl);
        _coverServer.Respond(ArchiveUrl, "image/jpeg", data);

        return data;
    }

    /// <summary>
    /// Lets Google Books and Open Library know the ISBN, and Google Books deliver its smaller cover
    /// </summary>
    /// <returns>The smaller image</returns>
    private byte[] RespondWithSmallerCover()
    {
        var data = CoverTestImages.CreateJpeg(filler: 2);

        _server.Respond(MetadataSource.GoogleBooks, 200, FakeMetadataServer.GoogleBooksHandwrittenAnswer);
        _server.RespondRecording(MetadataSource.OpenLibrary, $"open-library-{Isbn}.json");
        _coverServer.Respond(SmallerCoverUrl, "image/jpeg", data);

        return data;
    }

    /// <summary>
    /// Gets the stored covers
    /// </summary>
    /// <returns>The covers</returns>
    private async Task<IReadOnlyList<CoverImage>> GetStoredCoversAsync()
    {
        var factory = _factory ?? throw new InvalidOperationException("The test is not initialized.");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .CoverImages
                              .AsNoTracking()
                              .ToListAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Creates a client of a signed-in user
    /// </summary>
    /// <param name="sendCsrfHeader">Whether the client sends the anti-CSRF header</param>
    /// <returns>The client</returns>
    private async Task<HttpClient> CreateSignedInClientAsync(bool sendCsrfHeader = true)
    {
        var client = CreateClient();

        await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

        if (sendCsrfHeader)
        {
            client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);
        }

        return client;
    }

    /// <summary>
    /// Creates a client that behaves like <see cref="TsundokuApplicationFactory.CreateBrowserClient"/> for a server using the stubbed sources and covers
    /// </summary>
    /// <returns>The client</returns>
    private HttpClient CreateClient()
    {
        var factory = _factory ?? throw new InvalidOperationException("The test is not initialized.");

        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                                                                                   {
                                                                                       _server.ConfigureClients(services);
                                                                                       _coverServer.ConfigureClient(services);
                                                                                   }))
                      .CreateClient(new WebApplicationFactoryClientOptions
                                    {
                                        AllowAutoRedirect = false,
                                        BaseAddress = new Uri("https://localhost"),
                                        HandleCookies = true
                                    });
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), _provider.CreateSettings());
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }

        _provider.Dispose();
        _server.Dispose();
        _coverServer.Dispose();
    }

    #endregion // IAsyncDisposable
}