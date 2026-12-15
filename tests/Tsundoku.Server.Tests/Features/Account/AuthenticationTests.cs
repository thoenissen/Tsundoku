using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Server.Infrastructure.Authentication;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Server.Tests.Features.Account;

/// <summary>
/// Tests the Backend-for-Frontend authentication against a stubbed OpenID Connect provider
/// </summary>
[Trait("Category", "Integration")]
public sealed class AuthenticationTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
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
    /// Initializes a new instance of the <see cref="AuthenticationTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public AuthenticationTests(PostgreSqlFixture database)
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
    /// The sign-in redirects to the provider using the authorization code flow with PKCE
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LoginRedirectsToProvider()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            var authorizationRequest = await BrowserSignIn.StartAsync(client);
            var query = QueryHelpers.ParseQuery(authorizationRequest.Query);

            Assert.StartsWith(_provider.AuthorizationEndpoint, authorizationRequest.AbsoluteUri, StringComparison.Ordinal);
            Assert.Equal("code", query["response_type"].ToString());
            Assert.Equal(FakeOidcProvider.ClientId, query["client_id"].ToString());
            Assert.Equal("S256", query["code_challenge_method"].ToString());
            Assert.Equal("https://localhost/signin-oidc", query["redirect_uri"].ToString());
        }
    }

    /// <summary>
    /// The first sign-in creates the user with the culture of the browser and keeps the session in a cookie
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FirstSignInCreatesUser()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            var redirect = await BrowserSignIn.SignInAsync(client, _provider, "subject-1", "Alice", "/series", "de-DE,de;q=0.9,en;q=0.8");

            Assert.Equal("/series", redirect?.OriginalString);

            var user = await GetCurrentUserAsync(client);

            Assert.NotNull(user);
            Assert.Equal("Alice", user.DisplayName);
            Assert.Equal(SupportedCultures.German, user.Culture);

            await using (var scope = Factory.Services.CreateAsyncScope())
            {
                var stored = await scope.ServiceProvider
                                        .GetRequiredService<TsundokuDbContext>()
                                        .AppUsers
                                        .SingleAsync(appUser => appUser.KeycloakSubject == "subject-1", TestContext.Current.CancellationToken);

                Assert.Equal(user.Id, stored.Id);
            }
        }
    }

    /// <summary>
    /// The authentication cookie is HttpOnly, secure and limited to same-site requests
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AuthenticationCookieIsHardened()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            var authorizationRequest = await BrowserSignIn.StartAsync(client);
            var query = QueryHelpers.ParseQuery(authorizationRequest.Query);

            _provider.IssueTokens(query["nonce"].ToString(), "subject-2", "Bob");

            using (var callback = new HttpRequestMessage(HttpMethod.Post, "/signin-oidc"))
            {
                callback.Content = new FormUrlEncodedContent(new Dictionary<string, string>
                                                             {
                                                                 ["code"] = "authorization-code",
                                                                 ["state"] = query["state"].ToString()
                                                             });

                using (var response = await client.SendAsync(callback, TestContext.Current.CancellationToken))
                {
                    var cookie = response.Headers
                                         .GetValues("Set-Cookie")
                                         .Single(value => value.StartsWith(TsundokuAuthenticationServiceCollectionExtensions.CookieName + "=", StringComparison.Ordinal));

                    Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
                    Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
                    Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    /// <summary>
    /// Unauthenticated API requests are answered with 401 instead of a redirect
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/api/account/me")]
    [InlineData("/api/unknown")]
    public async Task UnauthenticatedApiRequestIsRejected(string path)
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, path))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                }
            }
        }
    }

    /// <summary>
    /// API requests without the anti-CSRF header are rejected, even for a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ApiRequestWithoutCsrfHeaderIsRejected()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "subject-3", "Carol");

            using (var response = await client.GetAsync("/api/account/me", TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }
    }

    /// <summary>
    /// An unknown API path of a signed-in user is answered with 404 instead of the client host page
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownApiPathReturnsNotFound()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "subject-4", "Dave");

            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, "/api/unknown"))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                }
            }
        }
    }

    /// <summary>
    /// The culture of the user can be changed and is returned on the next request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CultureCanBeChanged()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "subject-5", "Erin", acceptLanguage: "en-US");

            Assert.Equal(SupportedCultures.English, (await GetCurrentUserAsync(client))?.Culture);

            Assert.Equal(HttpStatusCode.NoContent, await UpdateCultureAsync(client, SupportedCultures.German));
            Assert.Equal(HttpStatusCode.BadRequest, await UpdateCultureAsync(client, "fr"));

            var user = await GetCurrentUserAsync(client);

            Assert.NotNull(user);
            Assert.Equal(SupportedCultures.German, user.Culture);

            await using (var scope = Factory.Services.CreateAsyncScope())
            {
                var stored = await scope.ServiceProvider
                                        .GetRequiredService<TsundokuDbContext>()
                                        .AppUsers
                                        .SingleAsync(appUser => appUser.Id == user.Id, TestContext.Current.CancellationToken);

                Assert.Equal(user.Id, stored.UpdatedBy);
            }
        }
    }

    /// <summary>
    /// Signing out ends the session of the application and redirects to the provider to end its session
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LogoutEndsBothSessions()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "subject-6", "Frank");

            using (var response = await client.PostAsync("/account/logout", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

                var location = response.Headers.Location ?? throw new InvalidOperationException("The sign-out did not redirect.");
                var query = QueryHelpers.ParseQuery(location.Query);

                Assert.StartsWith(_provider.EndSessionEndpoint, location.AbsoluteUri, StringComparison.Ordinal);
                Assert.False(string.IsNullOrEmpty(query["id_token_hint"].ToString()));
                Assert.Equal("https://localhost/signout-callback-oidc", query["post_logout_redirect_uri"].ToString());
            }

            Assert.Null(await GetCurrentUserAsync(client));
        }
    }

    /// <summary>
    /// Signing in again updates the display name instead of creating a second user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecondSignInUpdatesUser()
    {
        CurrentUserResponse? first;
        CurrentUserResponse? second;

        using (var client = Factory.CreateBrowserClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "subject-7", "Grace");

            first = await GetCurrentUserAsync(client);
        }

        using (var client = Factory.CreateBrowserClient())
        {
            await BrowserSignIn.SignInAsync(client, _provider, "subject-7", "Grace Hopper");

            second = await GetCurrentUserAsync(client);
        }

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal("Grace Hopper", second.DisplayName);
    }

    /// <summary>
    /// Gets the signed-in user
    /// </summary>
    /// <param name="client">Client of the browser</param>
    /// <returns>The user, or <see langword="null"/> if no user is signed in</returns>
    private static async Task<CurrentUserResponse?> GetCurrentUserAsync(HttpClient client)
    {
        using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, "/api/account/me"))
        {
            using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
            {
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    return null;
                }

                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                return await response.Content.ReadFromJsonAsync<CurrentUserResponse>(TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>
    /// Changes the culture of the signed-in user
    /// </summary>
    /// <param name="client">Client of the browser</param>
    /// <param name="culture">New culture</param>
    /// <returns>The status code of the response</returns>
    private static async Task<HttpStatusCode> UpdateCultureAsync(HttpClient client, string culture)
    {
        using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Put, "/api/account/culture"))
        {
            request.Content = JsonContent.Create(new UpdateCultureRequest
                                                 {
                                                     Culture = culture
                                                 });

            using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
            {
                return response.StatusCode;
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