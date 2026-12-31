using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

using Tsundoku.Data;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Infrastructure.Api;
using Tsundoku.Server.Infrastructure.Authentication;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the start of a link and the return from AniList as far as they do not access the database
/// </summary>
public sealed class AniListLinkEndpointsTests : IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path of the return from AniList
    /// </summary>
    private const string CallbackPath = "/api/anilist/callback";

    /// <summary>
    /// Real time in seconds after which a request fails
    /// </summary>
    private const int RequestTimeoutSeconds = 30;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Identifier of the signed-in user
    /// </summary>
    private static readonly Guid _userId = Guid.CreateVersion7();

    /// <summary>
    /// Stubbed authorization server of AniList
    /// </summary>
    private readonly FakeAniListServer _oauthServer = new();

    /// <summary>
    /// Stubbed GraphQL API of AniList
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Clock of the application
    /// </summary>
    private readonly TimerRecordingTimeProvider _timeProvider = new();

    /// <summary>
    /// Settings of the AniList API client
    /// </summary>
    private readonly Dictionary<string, string?> _settings = new()
                                                             {
                                                                 [SystemSettingKeys.AniListClientId] = "12345",
                                                                 [SystemSettingKeys.AniListClientSecret] = "anilist-client-secret",
                                                                 [SystemSettingKeys.GeneralPublicBaseUrl] = "https://app.example.com"
                                                             };

    /// <summary>
    /// Application with the endpoints
    /// </summary>
    private WebApplication? _application;

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Starting a link returns the address at AniList and keeps the pending link in a cookie the browser sends with the return
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StartReturnsAuthorizationUrl()
    {
        var (query, cookie) = await StartAsync();

        Assert.Equal("12345", query["client_id"]);
        Assert.Equal("https://app.example.com/api/anilist/callback", query["redirect_uri"]);
        Assert.False(string.IsNullOrEmpty(query["state"]));

        Assert.Equal("__Host-Tsundoku-AniList", cookie.Name.ToString());
        Assert.DoesNotContain(query["state"], cookie.Value.ToString(), StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromMinutes(15), cookie.MaxAge);
        AssertCookieAttributes(cookie);
    }

    /// <summary>
    /// Without an API client no link can be started
    /// </summary>
    /// <param name="missingSetting">Setting that is missing</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(SystemSettingKeys.AniListClientId)]
    [InlineData(SystemSettingKeys.AniListClientSecret)]
    public async Task StartWithoutApiClientIsRejected(string missingSetting)
    {
        _settings[missingSetting] = null;

        await using (var application = await StartApplicationAsync())
        {
            using (var response = await SendStartAsync(application))
            {
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                Assert.False(response.Headers.Contains(HeaderNames.SetCookie));
            }
        }
    }

    /// <summary>
    /// A return without a matching pending link is rejected without contacting AniList, and the pending link stays
    /// </summary>
    /// <param name="kind">Reason why the return does not match</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("missing state")]
    [InlineData("wrong state")]
    [InlineData("missing cookie")]
    [InlineData("expired")]
    public async Task InvalidStateIsRejected(string kind)
    {
        var (query, cookie) = await StartAsync();

        var state = kind switch
                    {
                        "missing state" => null,
                        "wrong state" => "wrong",
                        _ => query["state"]
                    };

        if (kind == "expired")
        {
            _timeProvider.Advance(TimeSpan.FromMinutes(15));
        }

        using (var response = await ReturnAsync(kind == "missing cookie" ? null : cookie, ("code", "code"), ("state", state)))
        {
            AssertOutcome(AniListLinkOutcome.InvalidState, response);
            Assert.False(response.Headers.Contains(HeaderNames.SetCookie));
        }

        AssertAniListWasNotContacted();
    }

    /// <summary>
    /// A user who denies the access is told so, and nothing else happens
    /// </summary>
    /// <param name="hasState">Whether AniList returns the value of the pending link</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeniedAccessIsReported(bool hasState)
    {
        var (query, cookie) = await StartAsync();

        using (var response = await ReturnAsync(cookie, ("error", "access_denied"), ("state", hasState ? query["state"] : null)))
        {
            AssertOutcome(AniListLinkOutcome.Denied, response);
            Assert.False(response.Headers.Contains(HeaderNames.SetCookie));
        }

        AssertAniListWasNotContacted();
    }

    /// <summary>
    /// A matching return without a usable code ends the pending link without contacting AniList
    /// </summary>
    /// <param name="code">Returned code</param>
    /// <param name="error">Returned error</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "server_error")]
    [InlineData("code", "server_error")]
    public async Task CallbackWithoutCodeIsReported(string? code, string? error)
    {
        var (query, cookie) = await StartAsync();

        using (var response = await ReturnAsync(cookie, ("code", code), ("error", error), ("state", query["state"])))
        {
            AssertOutcome(AniListLinkOutcome.Failed, response);

            var deletion = GetCookie(response);

            Assert.Equal(cookie.Name, deletion.Name);
            Assert.Equal(string.Empty, deletion.Value.ToString());
            Assert.True(deletion.Expires < DateTimeOffset.UtcNow);
            Assert.Null(deletion.MaxAge);
            AssertCookieAttributes(deletion);
        }

        AssertAniListWasNotContacted();
    }

    /// <summary>
    /// If AniList does not provide the account within 60 seconds, the user returns to the settings page
    /// </summary>
    /// <param name="isRateLimited">Whether the rate limit delays the account; otherwise the token is not issued</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExceededTimeLimitIsReported(bool isRateLimited)
    {
        if (isRateLimited)
        {
            _oauthServer.Respond(200, """{ "access_token": "access-token", "expires_in": 3600 }""");
            _server.RespondTooManyRequests("70");
        }
        else
        {
            _oauthServer.HoldResponse();
        }

        var (query, cookie) = await StartAsync();

        var request = ReturnAsync(cookie, ("code", "code"), ("state", query["state"]));

        await _timeProvider.WaitForDelayAsync(60);

        if (isRateLimited)
        {
            await _timeProvider.WaitForDelayAsync(70);
        }
        else
        {
            await _oauthServer.WaitForRequestAsync();
        }

        _timeProvider.AdvanceSeconds(59);

        Assert.False(request.IsCompleted);

        _timeProvider.AdvanceSeconds(1);

        using (var response = await request)
        {
            AssertOutcome(AniListLinkOutcome.Failed, response);
        }

        Assert.Equal(isRateLimited ? 1 : 0, _server.Requests.Count);
    }

    /// <summary>
    /// Asserts that the response redirects to the settings page with an outcome and is not kept by the browser
    /// </summary>
    /// <param name="outcome">Expected outcome</param>
    /// <param name="response">Response</param>
    private static void AssertOutcome(AniListLinkOutcome outcome, HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/settings?aniList={outcome}", response.Headers.Location?.OriginalString);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    /// <summary>
    /// Asserts the attributes without which browsers do not accept, send back or delete the cookie
    /// </summary>
    /// <param name="cookie">Cookie</param>
    private static void AssertCookieAttributes(SetCookieHeaderValue cookie)
    {
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(SameSiteMode.Lax, cookie.SameSite);
        Assert.Equal("/", cookie.Path.ToString());
        Assert.False(cookie.Domain.HasValue);
    }

    /// <summary>
    /// Gets the cookie set by a response
    /// </summary>
    /// <param name="response">Response</param>
    /// <returns>The cookie</returns>
    private static SetCookieHeaderValue GetCookie(HttpResponseMessage response)
    {
        return SetCookieHeaderValue.Parse(Assert.Single(response.Headers.GetValues(HeaderNames.SetCookie)));
    }

    /// <summary>
    /// Sends the request that starts a link
    /// </summary>
    /// <param name="application">Application</param>
    /// <returns>The response</returns>
    private static async Task<HttpResponseMessage> SendStartAsync(WebApplication application)
    {
        using (var client = application.GetTestClient())
        {
            client.BaseAddress = new Uri("https://localhost");

            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Post, "/api/anilist/link"))
            {
                return await client.SendAsync(request, TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>
    /// Asserts that neither the authorization server nor the GraphQL API received a request
    /// </summary>
    private void AssertAniListWasNotContacted()
    {
        Assert.Empty(_oauthServer.Requests);
        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// Starts a link
    /// </summary>
    /// <returns>The parameters of the address at AniList and the cookie with the pending link</returns>
    private async Task<(Dictionary<string, string> Query, SetCookieHeaderValue Cookie)> StartAsync()
    {
        using (var response = await SendStartAsync(_application ?? throw new InvalidOperationException("The test is not initialized.")))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var start = await response.Content.ReadFromJsonAsync<AniListLinkStartResponse>(TestContext.Current.CancellationToken);

            Assert.NotNull(start);

            var query = QueryHelpers.ParseQuery(new Uri(start.AuthorizationUrl).Query)
                                    .ToDictionary(parameter => parameter.Key, parameter => parameter.Value.ToString());

            return (query, GetCookie(response));
        }
    }

    /// <summary>
    /// Returns from AniList like a browser, which sends neither the anti-CSRF header nor the cookie of the sign-in
    /// </summary>
    /// <param name="cookie">Cookie with the pending link, or <see langword="null"/> if the browser has none</param>
    /// <param name="parameters">Parameters added by AniList; those without a value are left out</param>
    /// <returns>The response</returns>
    private async Task<HttpResponseMessage> ReturnAsync(SetCookieHeaderValue? cookie, params (string Name, string? Value)[] parameters)
    {
        var application = _application ?? throw new InvalidOperationException("The test is not initialized.");
        var path = QueryHelpers.AddQueryString(CallbackPath, parameters.Where(parameter => parameter.Value != null).ToDictionary(parameter => parameter.Name, parameter => parameter.Value));

        using (var client = application.GetTestClient())
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, path))
            {
                if (cookie != null)
                {
                    request.Headers.Add(HeaderNames.Cookie, $"{cookie.Name}={cookie.Value}");
                }

                return await client.SendAsync(request, TestContext.Current.CancellationToken)
                                   .WaitAsync(TimeSpan.FromSeconds(RequestTimeoutSeconds), TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>
    /// Starts an application with the endpoints, in which every request except the return from AniList is signed in
    /// </summary>
    /// <returns>The application</returns>
    private async Task<WebApplication> StartApplicationAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TimeProvider>(_timeProvider);
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddDbContext<TsundokuDbContext>(options => options.UseTsundokuDatabase("Host=localhost;Database=unused"));
        builder.Services.Configure<AniListOptions>(options =>
                                                   {
                                                       options.ClientId = _settings[SystemSettingKeys.AniListClientId];
                                                       options.ClientSecret = _settings[SystemSettingKeys.AniListClientSecret];
                                                   });
        builder.Services.Configure<GeneralOptions>(options => options.PublicBaseUrl = _settings[SystemSettingKeys.GeneralPublicBaseUrl]);
        builder.Services.AddTsundokuCovers();
        builder.Services.AddTsundokuAniList();
        _oauthServer.ConfigureOAuthClient(builder.Services);
        _server.ConfigureClient(builder.Services);

        var application = builder.Build();

        application.UseTsundokuAntiCsrf();
        application.Use((context, next) =>
                        {
                            if (ApiPaths.IsAniListCallbackRequest(context.Request) == false)
                            {
                                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TsundokuClaimTypes.UserId, _userId.ToString())], "Test"));
                            }

                            return next(context);
                        });
        application.MapGroup("/api")
                   .MapAniListLinkEndpoints();

        await application.StartAsync(TestContext.Current.CancellationToken);

        return application;
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _application = await StartApplicationAsync();
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // Ends a response that is held back, for which disposing the application would otherwise wait.
        _oauthServer.Dispose();
        _server.Dispose();

        if (_application != null)
        {
            await _application.DisposeAsync();
        }
    }

    #endregion // IAsyncDisposable
}