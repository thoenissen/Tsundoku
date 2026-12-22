using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;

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
    /// Creates a client that behaves like <see cref="TsundokuApplicationFactory.CreateBrowserClient"/> for a server using the stubbed AniList
    /// </summary>
    /// <returns>The client</returns>
    private HttpClient CreateClient()
    {
        var factory = _factory ?? throw new InvalidOperationException("The test is not initialized.");

        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(_server.ConfigureClient))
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
    }

    #endregion // IAsyncDisposable
}