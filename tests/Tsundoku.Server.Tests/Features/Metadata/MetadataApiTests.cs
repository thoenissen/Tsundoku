using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

using Tsundoku.Server.Features.Metadata.GoogleBooks;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the metadata endpoint within the whole application
/// </summary>
[Trait("Category", "Integration")]
public sealed class MetadataApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path of the endpoint with a recorded ISBN
    /// </summary>
    private const string MetadataPath = "/api/metadata/isbn/9783551756367";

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
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public MetadataApiTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The ISBN of a German manga is resolved with series and number, and the source is returned with a readable name
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task GermanMangaIsResolved()
    {
        _server.RespondRecording(MetadataSource.Dnb, "dnb-9783551756367.xml");

        using (var client = await CreateSignedInClientAsync())
        {
            var result = await client.GetFromJsonAsync<JsonElement>(MetadataPath, TestContext.Current.CancellationToken);

            Assert.Equal("Dnb", result.GetProperty("source").GetString());
            Assert.Equal("One piece", result.GetProperty("seriesTitle").GetString());
            Assert.Equal(26, result.GetProperty("volumeNumber").GetDecimal());
            Assert.Equal(2003, result.GetProperty("releaseDate").GetProperty("year").GetInt32());
        }
    }

    /// <summary>
    /// An ISBN no source knows is not found, while a failed source is reported
    /// </summary>
    /// <param name="statusCode">Status code of Open Library</param>
    /// <param name="expected">Expected status code of the endpoint</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404, HttpStatusCode.NotFound)]
    [InlineData(500, HttpStatusCode.BadGateway)]
    public async Task MissingResultIsReported(int statusCode, HttpStatusCode expected)
    {
        _server.Respond(MetadataSource.OpenLibrary, statusCode, string.Empty);

        using (var client = await CreateSignedInClientAsync())
        {
            using (var response = await client.GetAsync(MetadataPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(expected, response.StatusCode);
            }
        }
    }

    /// <summary>
    /// The lookup requires a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnonymousLookupIsRejected()
    {
        using (var client = CreateClient())
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, MetadataPath))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                }
            }
        }

        Assert.Empty(_server.GetRequests(MetadataSource.Dnb));
    }

    /// <summary>
    /// An API key saved on the system settings page is used by the next lookup
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SavedApiKeyIsUsed()
    {
        using (var client = await CreateSignedInClientAsync())
        {
            var settings = new UpdateSystemSettingsRequest
                           {
                               GoogleBooksApiKey = "google-books-api-key"
                           };

            using (var response = await client.PutAsJsonAsync("/api/settings/system", settings, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            using (var response = await client.GetAsync(MetadataPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }
        }

        var headers = Assert.Single(_server.GetRequests(MetadataSource.GoogleBooks)).Headers;

        Assert.NotNull(headers);
        Assert.Equal("google-books-api-key", Assert.Single(Assert.Single(headers, header => string.Equals(header.Key, GoogleBooksMetadataProvider.ApiKeyHeader, StringComparison.OrdinalIgnoreCase)).Value));
    }

    /// <summary>
    /// Creates a client of a signed-in user that sends the anti-CSRF header
    /// </summary>
    /// <returns>The client</returns>
    private async Task<HttpClient> CreateSignedInClientAsync()
    {
        var client = CreateClient();

        await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return client;
    }

    /// <summary>
    /// Creates a client that behaves like <see cref="TsundokuApplicationFactory.CreateBrowserClient"/> for a server using the stubbed sources
    /// </summary>
    /// <returns>The client</returns>
    private HttpClient CreateClient()
    {
        var factory = _factory ?? throw new InvalidOperationException("The test is not initialized.");

        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(_server.ConfigureClients))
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