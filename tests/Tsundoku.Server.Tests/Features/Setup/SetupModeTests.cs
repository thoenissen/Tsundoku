using System.Net;
using System.Net.Http.Json;

using Microsoft.Extensions.Logging;

using Tsundoku.Server.Features.Setup;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Tests.Features.Setup;

/// <summary>
/// Tests the setup mode of a server started with an empty database
/// </summary>
[Trait("Category", "Integration")]
public sealed class SetupModeTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupModeTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public SetupModeTests(PostgreSqlFixture database)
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
    /// The server writes a setup token to the log
    /// </summary>
    [Fact]
    public void SetupTokenIsLogged()
    {
        var token = Factory.GetLoggedSetupToken();

        Assert.NotNull(token);
        Assert.Equal(SetupService.TokenLength, token.Length);
        Assert.Contains(Factory.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains(token, StringComparison.Ordinal));
    }

    /// <summary>
    /// Pages of the application are redirected to the setup wizard
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/")]
    [InlineData("/series")]
    [InlineData("/account/login")]
    [InlineData("/signin-oidc")]
    public async Task PagesRedirectToSetup(string path)
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await client.GetAsync(path, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.Equal("/setup", response.Headers.Location?.OriginalString);
            }
        }
    }

    /// <summary>
    /// The setup page, the static files of the client and the health endpoint stay reachable
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/setup")]
    [InlineData("/_framework/blazor.webassembly.js")]
    [InlineData("/css/app.css")]
    [InlineData("/manifest.webmanifest")]
    [InlineData("/health")]
    public async Task SetupResourcesAreReachable(string path)
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await client.GetAsync(path, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }
        }
    }

    /// <summary>
    /// The setup page serves the client host page
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SetupPageServesClient()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            var content = await client.GetStringAsync("/setup", TestContext.Current.CancellationToken);

            Assert.Contains("<div id=\"app\">", content, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Other API endpoints answer 503 with a header telling the client to open the setup, even if the path has a file extension
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/api/account/me")]
    [InlineData("/api/export.json")]
    public async Task ApiReportsSetupRequired(string path)
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, path))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
                    Assert.True(response.Headers.Contains(ApiHeaders.SetupRequired));
                }
            }
        }
    }

    /// <summary>
    /// The setup status suggests the public base URL of the request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StatusSuggestsPublicBaseUrl()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, "/api/setup"))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                    var status = await response.Content.ReadFromJsonAsync<SetupStatusResponse>(TestContext.Current.CancellationToken);

                    Assert.Equal("https://localhost", status?.SuggestedPublicBaseUrl);
                }
            }
        }
    }

    /// <summary>
    /// The setup API rejects requests without the anti-CSRF header
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SetupApiRequiresCsrfHeader()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await client.GetAsync("/api/setup", TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync());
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
    }

    #endregion // IAsyncDisposable
}