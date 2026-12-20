using System.Net;
using System.Net.Http.Json;
using System.Text;

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Tsundoku.Data;
using Tsundoku.Server.Features.Setup;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Tests.Features.Setup;

/// <summary>
/// Tests the setup API from the setup token to the first sign-in
/// </summary>
[Trait("Category", "Integration")]
public sealed class SetupApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// OpenID Connect provider entered in the setup
    /// </summary>
    private readonly FakeOidcProvider _provider = new();

    /// <summary>
    /// Connection string of the application database
    /// </summary>
    private string _connectionString = string.Empty;

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public SetupApiTests(PostgreSqlFixture database)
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
    /// A wrong setup token is rejected
    /// </summary>
    /// <param name="token">Entered token</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("")]
    [InlineData("0123456789abcdef0123456789abcdef")]
    public async Task WrongTokenIsRejected(string token)
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendAsync(client, "/api/setup/token", token, null))
            {
                await AssertErrorAsync(response, HttpStatusCode.Unauthorized, SetupError.InvalidSetupToken);
            }

            using (var response = await SendAsync(client, "/api/setup", token, CreateRequest(_provider.Authority)))
            {
                await AssertErrorAsync(response, HttpStatusCode.Unauthorized, SetupError.InvalidSetupToken);
            }
        }

        Assert.True(Factory.Services.GetRequiredService<SetupService>().IsSetupRequired);
    }

    /// <summary>
    /// The logged setup token is accepted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LoggedTokenIsAccepted()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendAsync(client, "/api/setup/token", GetToken(), null))
            {
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }
        }
    }

    /// <summary>
    /// An authority that cannot be reached is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreachableAuthorityIsRejected()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendAsync(client, "/api/setup", GetToken(), CreateRequest("http://127.0.0.1:1/realms/tsundoku")))
            {
                await AssertErrorAsync(response, HttpStatusCode.BadRequest, SetupError.AuthorityUnreachable);
            }
        }

        Assert.True(Factory.Services.GetRequiredService<SetupService>().IsSetupRequired);
    }

    /// <summary>
    /// An authority without a discovery document is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AuthorityWithoutDiscoveryDocumentIsRejected()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendAsync(client, "/api/setup", GetToken(), CreateRequest(_provider.ServerUrl + "/realms/unknown")))
            {
                await AssertErrorAsync(response, HttpStatusCode.BadRequest, SetupError.InvalidDiscoveryDocument);
            }
        }
    }

    /// <summary>
    /// An authority whose discovery document reports another issuer is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task IssuerMismatchIsRejected()
    {
        _provider.StubDiscoveryDocument("https://auth.example.com/realms/other", "/realms/other");

        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendAsync(client, "/api/setup", GetToken(), CreateRequest(_provider.ServerUrl + "/realms/other")))
            {
                await AssertErrorAsync(response, HttpStatusCode.BadRequest, SetupError.IssuerMismatch);
            }
        }
    }

    /// <summary>
    /// Invalid settings are rejected before the authority is contacted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task InvalidSettingsAreRejected()
    {
        var request = CreateRequest(_provider.Authority);

        request.ClientSecret = " ";

        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendAsync(client, "/api/setup", GetToken(), request))
            {
                await AssertErrorAsync(response, HttpStatusCode.BadRequest, SetupError.MissingClientSecret);
            }
        }
    }

    /// <summary>
    /// Completing the setup stores the settings, ends the setup mode and enables the sign-in without a restart
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CompletedSetupEnablesSignInWithoutRestart()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            var token = GetToken();
            var handlerOptions = Factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>();
            var configurationManagerBeforeSetup = handlerOptions.Get(OpenIdConnectDefaults.AuthenticationScheme).ConfigurationManager;

            using (var response = await SendAsync(client, "/api/setup", token, CreateRequest(_provider.Authority + "/")))
            {
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }

            var options = handlerOptions.Get(OpenIdConnectDefaults.AuthenticationScheme);

            Assert.Equal(_provider.Authority, options.Authority);
            Assert.Equal(FakeOidcProvider.ClientId, options.ClientId);
            Assert.Equal(FakeOidcProvider.ClientSecret, options.ClientSecret);
            Assert.NotSame(configurationManagerBeforeSetup, options.ConfigurationManager);
            Assert.False(Factory.Services.GetRequiredService<SetupService>().IsSetupRequired);

            await AssertSettingsStoredAsync();

            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, "/api/setup"))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                }
            }

            using (var response = await SendAsync(client, "/api/setup", token, CreateRequest(_provider.Authority)))
            {
                await AssertErrorAsync(response, HttpStatusCode.NotFound, SetupError.SetupCompleted);
            }

            using (var response = await SendRawAsync(client, token, "{ not json"))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            var redirect = await BrowserSignIn.SignInAsync(client, _provider, "user-1", "Alice", "/series");

            Assert.Equal("/series", redirect?.OriginalString);

            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, "/api/account/me"))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                }
            }
        }
    }

    /// <summary>
    /// Of two simultaneous submissions only one is stored; the other one is told that the setup is already complete
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SimultaneousSubmissionsCompleteOnce()
    {
        var authority = _provider.ServerUrl + "/realms/slow";

        _provider.StubDiscoveryDocument(authority, "/realms/slow", TimeSpan.FromMilliseconds(500));

        var token = GetToken();

        using (var client = Factory.CreateBrowserClient())
        {
            var first = SendAsync(client, "/api/setup", token, CreateRequest(authority));
            var second = SendAsync(client, "/api/setup", token, CreateRequest(authority));
            var responses = await Task.WhenAll(first, second);

            try
            {
                Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);

                await AssertErrorAsync(responses.Single(response => response.StatusCode != HttpStatusCode.NoContent), HttpStatusCode.NotFound, SetupError.SetupCompleted);
            }
            finally
            {
                foreach (var response in responses)
                {
                    response.Dispose();
                }
            }
        }

        Assert.False(Factory.Services.GetRequiredService<SetupService>().IsSetupRequired);
    }

    /// <summary>
    /// A malformed body is rejected while the setup is available
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MalformedBodyIsRejected()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendRawAsync(client, GetToken(), "{ not json"))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }

            using (var response = await SendRawAsync(client, GetToken(), "null"))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }

        Assert.True(Factory.Services.GetRequiredService<SetupService>().IsSetupRequired);
    }

    /// <summary>
    /// The lock-out recovery documented in the operations guide re-enables the setup mode after a restart
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LockOutRecoveryReenablesSetupMode()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await SendAsync(client, "/api/setup", GetToken(), CreateRequest(_provider.Authority)))
            {
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }
        }

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider
                       .GetRequiredService<TsundokuDbContext>()
                       .Database
                       .ExecuteSqlRawAsync("DELETE FROM system_settings WHERE key LIKE 'Oidc:%';", TestContext.Current.CancellationToken);
        }

        await using (var restarted = new TsundokuApplicationFactory(_connectionString, CreateSettings()))
        {
            Assert.True(restarted.Services.GetRequiredService<SetupService>().IsSetupRequired);
            Assert.NotNull(restarted.GetLoggedSetupToken());
        }
    }

    /// <summary>
    /// Creates the configuration values of the server, which allow the provider without TLS
    /// </summary>
    /// <returns>The configuration values</returns>
    private static Dictionary<string, string> CreateSettings()
    {
        return new Dictionary<string, string>
               {
                   [$"{OidcOptions.SectionName}:{nameof(OidcOptions.RequireHttpsMetadata)}"] = "false"
               };
    }

    /// <summary>
    /// Creates valid settings
    /// </summary>
    /// <param name="authority">Authority of the provider</param>
    /// <returns>The settings</returns>
    private static SetupRequest CreateRequest(string authority)
    {
        return new SetupRequest
               {
                   PublicBaseUrl = "https://app.example.com/",
                   Authority = authority,
                   ClientId = FakeOidcProvider.ClientId,
                   ClientSecret = FakeOidcProvider.ClientSecret
               };
    }

    /// <summary>
    /// Sends a setup request
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="path">Path of the endpoint</param>
    /// <param name="token">Setup token</param>
    /// <param name="body">Settings, or <see langword="null"/> for an empty body</param>
    /// <returns>The response</returns>
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string token, SetupRequest? body)
    {
        using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Post, path))
        {
            request.Headers.Add(ApiHeaders.SetupToken, token);

            if (body != null)
            {
                request.Content = JsonContent.Create(body);
            }

            return await client.SendAsync(request, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Sends a setup request with a raw JSON body
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="token">Setup token</param>
    /// <param name="json">Body of the request</param>
    /// <returns>The response</returns>
    private static async Task<HttpResponseMessage> SendRawAsync(HttpClient client, string token, string json)
    {
        using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Post, "/api/setup"))
        {
            request.Headers.Add(ApiHeaders.SetupToken, token);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            return await client.SendAsync(request, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Asserts that a request was rejected for a reason
    /// </summary>
    /// <param name="response">Response</param>
    /// <param name="statusCode">Expected status code</param>
    /// <param name="error">Expected reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode statusCode, SetupError error)
    {
        Assert.Equal(statusCode, response.StatusCode);

        var content = await response.Content.ReadFromJsonAsync<SetupErrorResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(error, content?.Error);
    }

    /// <summary>
    /// Gets the setup token written to the log
    /// </summary>
    /// <returns>The setup token</returns>
    private string GetToken()
    {
        return Factory.GetLoggedSetupToken() ?? throw new InvalidOperationException("No setup token was logged.");
    }

    /// <summary>
    /// Asserts that the settings were stored with an encrypted client secret
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertSettingsStoredAsync()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var settings = await scope.ServiceProvider
                                      .GetRequiredService<TsundokuDbContext>()
                                      .SystemSettings
                                      .AsNoTracking()
                                      .ToDictionaryAsync(setting => setting.Key, TestContext.Current.CancellationToken);

            Assert.Equal(_provider.Authority, settings[SystemSettingKeys.OidcAuthority].Value);
            Assert.Equal(FakeOidcProvider.ClientId, settings[SystemSettingKeys.OidcClientId].Value);
            Assert.Equal("https://app.example.com", settings[SystemSettingKeys.GeneralPublicBaseUrl].Value);
            Assert.True(settings[SystemSettingKeys.OidcClientSecret].IsSecret);
            Assert.NotEqual(FakeOidcProvider.ClientSecret, settings[SystemSettingKeys.OidcClientSecret].Value);
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _connectionString = await _database.CreateDatabaseAsync();
        _factory = new TsundokuApplicationFactory(_connectionString, CreateSettings());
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