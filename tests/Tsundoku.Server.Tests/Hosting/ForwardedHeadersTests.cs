using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

using Tsundoku.Server.Tests.Infrastructure;

namespace Tsundoku.Server.Tests.Hosting;

/// <summary>
/// Tests that the server evaluates the forwarded headers of the reverse proxy
/// </summary>
[Trait("Category", "Integration")]
public sealed class ForwardedHeadersTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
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
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ForwardedHeadersTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ForwardedHeadersTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory Factory => _factory ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The redirect URI of the sign-in uses the scheme and host forwarded by the proxy
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RedirectUriUsesForwardedSchemeAndHost()
    {
        var options = new WebApplicationFactoryClientOptions
                      {
                          AllowAutoRedirect = false
                      };

        using (var client = Factory.CreateClient(options))
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, "/account/login"))
            {
                request.Headers.Add("X-Forwarded-Proto", "https");
                request.Headers.Add("X-Forwarded-Host", "app.example.com");
                request.Headers.Add("X-Forwarded-For", "203.0.113.10");

                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

                    var location = response.Headers.Location ?? throw new InvalidOperationException("The sign-in did not redirect.");
                    var query = QueryHelpers.ParseQuery(location.Query);

                    Assert.Equal("https://app.example.com/signin-oidc", query["redirect_uri"].ToString());
                }
            }
        }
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
    }

    #endregion // IAsyncDisposable
}