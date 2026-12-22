using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Tests.Features.Covers;
using Tsundoku.Server.Tests.Features.Sync;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the AniList endpoints within the whole application
/// </summary>
[Trait("Category", "Integration")]
public sealed class AniListApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path of the search endpoint
    /// </summary>
    private const string SearchPath = "/api/anilist/search?query=text";

    /// <summary>
    /// Address of a cover on AniList
    /// </summary>
    private const string CoverUrl = "https://s4.anilist.co/file/anilistcdn/media/manga/cover/large/bx1-AbC123.jpg";

    /// <summary>
    /// Path of the application that serves the cover
    /// </summary>
    private const string CoverPath = "/api/anilist/covers/large/bx1-AbC123.jpg";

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
    /// Stubbed AniList
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Stubbed server of AniList's covers
    /// </summary>
    private readonly FakeCoverServer _coverServer = new();

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public AniListApiTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A signed-in user can search AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SignedInUserCanSearch()
    {
        _server.Respond(200, FakeAniListServer.SearchResult);

        using (var client = CreateClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, SearchPath))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                    var result = await response.Content.ReadFromJsonAsync<List<AniListMediaResponse>>(TestContext.Current.CancellationToken);

                    Assert.NotNull(result);
                    Assert.Equal([1, 2, 3], result.Select(media => media.Id));
                }
            }
        }
    }

    /// <summary>
    /// The search requires a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnonymousSearchIsRejected()
    {
        using (var client = CreateClient())
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, SearchPath))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                }
            }
        }

        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// The cover of a search result loads like an image element requests it: from the application and without the anti-CSRF header
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SearchCoverLoadsLikeAnImage()
    {
        var data = CoverTestImages.CreateJpeg();

        _server.Respond(200, FakeAniListServer.SearchResult);
        _coverServer.Respond(CoverUrl, "image/jpeg", data);

        using (var client = CreateClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, SearchPath))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    var result = await response.Content.ReadFromJsonAsync<List<AniListMediaResponse>>(TestContext.Current.CancellationToken);

                    Assert.NotNull(result);

                    using (var coverResponse = await client.GetAsync(result[0].CoverImageUrl, TestContext.Current.CancellationToken))
                    {
                        Assert.Equal(HttpStatusCode.OK, coverResponse.StatusCode);
                        Assert.Equal(data, await coverResponse.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
                    }
                }
            }
        }
    }

    /// <summary>
    /// The covers of search results require a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnonymousCoverRequestIsRejected()
    {
        using (var client = CreateClient())
        {
            using (var response = await client.GetAsync(CoverPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
        }

        Assert.Empty(_coverServer.Requests);
    }

    /// <summary>
    /// The cover shown in the search is stored without another download, and a series with an edition and volumes can refer to it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesIsCreatedWithCoverOfSearchResult()
    {
        var data = CoverTestImages.CreateJpeg();
        var coverId = Guid.CreateVersion7();

        _coverServer.Respond(CoverUrl, "image/jpeg", data);

        using (var client = CreateClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

            Assert.Equal(data, await client.GetByteArrayAsync(CoverPath, TestContext.Current.CancellationToken));

            client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

            using (var response = await client.PutAsync($"{CoverPath}/{coverId}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                Assert.Equal($"/api/covers/{coverId}", response.Headers.Location?.ToString());
            }

            var series = SyncCommandFactory.CreateSeries() with
                                                           {
                                                               CoverImageId = coverId
                                                           };

            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volumes = new[] { SyncCommandFactory.CreateVolume(edition.EntityId, 1), SyncCommandFactory.CreateVolume(edition.EntityId, 2) };
            var request = new SyncCommandsRequest
                          {
                              Commands = [series, edition, .. volumes]
                          };

            using (var response = await client.PostAsJsonAsync("/api/sync/commands", request, TestContext.Current.CancellationToken))
            {
                var results = await response.Content.ReadFromJsonAsync<SyncCommandsResponse>(TestContext.Current.CancellationToken);

                Assert.NotNull(results);
                Assert.All(results.Results, result => Assert.Equal(SyncCommandStatus.Applied, result.Status));
            }

            var changes = await client.GetFromJsonAsync<SyncChangesResponse>("/api/sync/changes", TestContext.Current.CancellationToken);

            Assert.NotNull(changes);

            var storedSeries = Assert.Single(changes.Series);

            Assert.Equal((series.EntityId, coverId), (storedSeries.Id, storedSeries.CoverImageId));
            Assert.Equal((edition.EntityId, series.EntityId), (Assert.Single(changes.Editions).Id, Assert.Single(changes.Editions).SeriesId));
            Assert.Equal(volumes.Select(volume => volume.EntityId), changes.Volumes.OrderBy(volume => volume.Number).Select(volume => volume.Id));
            Assert.Equal(data, await client.GetByteArrayAsync($"/api/covers/{coverId}", TestContext.Current.CancellationToken));
        }

        Assert.Equal(CoverUrl, Assert.Single(await GetStoredCoversAsync()).Source);
        Assert.Equal([CoverUrl], _coverServer.Requests);
    }

    /// <summary>
    /// Repeating the request, for example because the response was lost, stores the cover only once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoringCoverAgainIsHarmless()
    {
        var coverId = Guid.CreateVersion7();

        _coverServer.Respond(CoverUrl, "image/jpeg", CoverTestImages.CreateJpeg());

        using (var client = CreateClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

            client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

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
    /// Storing a cover requires a signed-in user and, unlike loading it, the anti-CSRF header
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoringCoverRequiresUserAndCsrfHeader()
    {
        var path = $"{CoverPath}/{Guid.CreateVersion7()}";

        using (var client = CreateClient())
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Put, path))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                }
            }

            await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

            using (var response = await client.PutAsync(path, null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }

        Assert.Empty(_coverServer.Requests);
        Assert.Empty(await GetStoredCoversAsync());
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
    /// Creates a client that behaves like <see cref="TsundokuApplicationFactory.CreateBrowserClient"/> for a server using the stubbed AniList and its covers
    /// </summary>
    /// <returns>The client</returns>
    private HttpClient CreateClient()
    {
        var factory = _factory ?? throw new InvalidOperationException("The test is not initialized.");

        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                                                                                   {
                                                                                       _server.ConfigureClient(services);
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