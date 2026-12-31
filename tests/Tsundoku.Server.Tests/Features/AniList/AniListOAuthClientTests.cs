using System.Text.Json;

using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Infrastructure.Logging;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the requests of <see cref="AniListOAuthClient"/> and how it reports failures
/// </summary>
public sealed class AniListOAuthClientTests : IAsyncDisposable
{
    #region Constants

    /// <summary>
    /// Client secret of the API client
    /// </summary>
    private const string ClientSecret = "anilist-client-secret";

    /// <summary>
    /// Authorization code
    /// </summary>
    private const string Code = "authorization-code";

    /// <summary>
    /// Text in the bodies of failed responses
    /// </summary>
    private const string ResponseText = "text-of-the-response";

    /// <summary>
    /// Redirect URL of the API client
    /// </summary>
    private const string RedirectUrl = "https://app.example.com/api/anilist/callback";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Stubbed authorization server
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Log entries of the client
    /// </summary>
    private readonly CapturingLoggerProvider _logs = new();

    /// <summary>
    /// Services of the client
    /// </summary>
    private readonly ServiceProvider _services;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListOAuthClientTests"/> class
    /// </summary>
    public AniListOAuthClientTests()
    {
        _services = CreateServices(_ =>
                                   {
                                   });
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The address at AniList contains the encoded parameters of the authorization code grant
    /// </summary>
    [Fact]
    public void AuthorizationUrlContainsEncodedParameters()
    {
        var url = new Uri(AniListOAuthClient.CreateAuthorizationUrl("1&2", RedirectUrl, "state+/="));
        var query = QueryHelpers.ParseQuery(url.Query);

        Assert.Equal("https://anilist.co/api/v2/oauth/authorize", url.GetLeftPart(UriPartial.Path));
        Assert.Equal(4, query.Count);
        Assert.Equal("1&2", query["client_id"]);
        Assert.Equal(RedirectUrl, query["redirect_uri"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("state+/=", query["state"]);
        Assert.Contains("redirect_uri=https%3A%2F%2Fapp.example.com%2Fapi%2Fanilist%2Fcallback", url.Query, StringComparison.Ordinal);
    }

    /// <summary>
    /// The code is exchanged together with the credentials of the API client
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CodeIsRedeemed()
    {
        _server.Respond(200, """{ "token_type": "Bearer", "expires_in": 3600, "access_token": "access-token", "refresh_token": "unused" }""");

        var token = await RedeemAsync(_services);

        Assert.Equal("access-token", token.Value);
        Assert.Equal(TimeSpan.FromHours(1), token.Lifetime);

        var request = Assert.Single(_server.Requests);

        Assert.Equal(("POST", "/api/v2/oauth/token"), (request.Method, request.Path));
        Assert.NotNull(request.Body);

        var body = JsonSerializer.Deserialize<Dictionary<string, string>>(request.Body);

        Assert.Equal(new Dictionary<string, string>
                     {
                         ["grant_type"] = "authorization_code",
                         ["client_id"] = "12345",
                         ["client_secret"] = ClientSecret,
                         ["redirect_uri"] = RedirectUrl,
                         ["code"] = Code
                     },
                     body);
    }

    /// <summary>
    /// Without a usable lifetime in the response, the token is valid for the year AniList guarantees
    /// </summary>
    /// <param name="body">Body of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("""{ "access_token": "access-token" }""")]
    [InlineData("""{ "access_token": "access-token", "expires_in": 0 }""")]
    public async Task MissingLifetimeIsReplacedByOneYear(string body)
    {
        _server.Respond(200, body);

        Assert.Equal(TimeSpan.FromDays(365), (await RedeemAsync(_services)).Lifetime);
    }

    /// <summary>
    /// A response without a token is reported, the code is not sent again, and the log contains nothing confidential
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="body">Body of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(400, $$"""{ "error": "invalid_request", "message": "{{ResponseText}}" }""")]
    [InlineData(500, ResponseText)]
    [InlineData(200, $"<html>{ResponseText}</html>")]
    [InlineData(200, "null")]
    [InlineData(200, $$"""{ "message": "{{ResponseText}}" }""")]
    [InlineData(302, ResponseText)]
    public async Task UnusableResponseIsReported(int statusCode, string body)
    {
        _server.Respond(statusCode, body);

        await Assert.ThrowsAsync<AniListException>(() => RedeemAsync(_services));

        Assert.Single(_server.Requests);
        Assert.Contains(_logs.Entries, entry => entry.Category == typeof(AniListOAuthClient).FullName && entry.Level == LogLevel.Warning);
        AssertLogsAreClean();
    }

    /// <summary>
    /// The timeout of the client is reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ClientTimeoutIsReported()
    {
        _server.HoldResponse();

        await using (var services = CreateServices(client => client.Timeout = TimeSpan.FromMilliseconds(200)))
        {
            await Assert.ThrowsAsync<AniListException>(() => RedeemAsync(services));
        }

        AssertLogsAreClean();
    }

    /// <summary>
    /// The cancellation by the caller is not reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellationByCallerPassesThrough()
    {
        _server.HoldResponse();

        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            var request = _services.GetRequiredService<AniListOAuthClient>().RedeemCodeAsync(Code, RedirectUrl, cancellation.Token);

            await _server.WaitForRequestAsync();
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        }

        Assert.DoesNotContain(_logs.Entries, entry => entry.Category == typeof(AniListOAuthClient).FullName);
    }

    /// <summary>
    /// Redeems the code
    /// </summary>
    /// <param name="services">Services of the client</param>
    /// <returns>The access token</returns>
    private static Task<AniListAccessToken> RedeemAsync(ServiceProvider services)
    {
        return services.GetRequiredService<AniListOAuthClient>()
                       .RedeemCodeAsync(Code, RedirectUrl, TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Asserts that no log entry contains the code, the client secret or the body of a response
    /// </summary>
    private void AssertLogsAreClean()
    {
        Assert.All(_logs.Entries,
                   entry => Assert.All([entry.Message, entry.Exception?.ToString() ?? string.Empty],
                                       text =>
                                       {
                                           Assert.DoesNotContain(Code, text, StringComparison.Ordinal);
                                           Assert.DoesNotContain(ClientSecret, text, StringComparison.Ordinal);
                                           Assert.DoesNotContain(ResponseText, text, StringComparison.Ordinal);
                                       }));
    }

    /// <summary>
    /// Creates the services of the client
    /// </summary>
    /// <param name="configureClient">Additional configuration of the HTTP client</param>
    /// <returns>The services</returns>
    private ServiceProvider CreateServices(Action<HttpClient> configureClient)
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace)
                                              .AddProvider(_logs));
        services.Configure<AniListOptions>(options =>
                                           {
                                               options.ClientId = "12345";
                                               options.ClientSecret = ClientSecret;
                                           });
        services.AddTsundokuAniList();
        services.AddHttpClient<AniListOAuthClient>(configureClient);
        _server.ConfigureOAuthClient(services);

        return services.BuildServiceProvider();
    }

    #endregion // Methods

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // Ends a response that is held back, for which disposing the services would otherwise wait.
        _server.Dispose();

        await _services.DisposeAsync();
    }

    #endregion // IAsyncDisposable
}