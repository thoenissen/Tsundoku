using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Features.Covers;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests linking AniList accounts within the whole application
/// </summary>
[Trait("Category", "Integration")]
public sealed class AniListLinkApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path of the link of the signed-in user
    /// </summary>
    private const string LinkPath = "/api/anilist/link";

    /// <summary>
    /// Client secret of the AniList API client
    /// </summary>
    private const string ClientSecret = "anilist-client-secret";

    /// <summary>
    /// Authorization code
    /// </summary>
    private const string Code = "anilist-authorization-code";

    /// <summary>
    /// Start of the address of an avatar on AniList
    /// </summary>
    private const string AvatarAddress = "https://s4.anilist.co/file/anilistcdn/user/avatar/large/";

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
    /// Stubbed authorization server of AniList
    /// </summary>
    private readonly FakeAniListServer _oauthServer = new();

    /// <summary>
    /// Stubbed GraphQL API of AniList
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Stubbed image server of AniList
    /// </summary>
    private readonly FakeCoverServer _coverServer = new();

    /// <summary>
    /// Factory that provides the log and the database of the server
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    /// <summary>
    /// Factory that runs the server with the stubbed AniList
    /// </summary>
    private WebApplicationFactory<Program>? _application;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListLinkApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public AniListLinkApiTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server with the stubbed AniList
    /// </summary>
    private WebApplicationFactory<Program> Application => _application ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A linked account is stored with its avatar and expiry, and the change is recorded as made by the user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LinkStoresAccountAndExpiry()
    {
        var avatar = RespondAccount("token-1", 7, "Alice");

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            var before = DateTimeOffset.UtcNow;

            Assert.Null((await GetLinkAsync(client)).Account);
            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));

            var link = await GetLinkAsync(client);

            Assert.True(link.IsConfigured);
            Assert.NotNull(link.Account);
            Assert.Equal("Alice", link.Account.UserName);
            Assert.InRange(link.Account.ExpiresAt, before.AddHours(1).AddSeconds(-1), DateTimeOffset.UtcNow.AddHours(1).AddSeconds(1));
            Assert.Equal(avatar, await client.GetByteArrayAsync($"/api/covers/{link.Account.AvatarImageId}", TestContext.Current.CancellationToken));
        }

        var user = await GetUserAsync("user-1");

        Assert.Equal(7, user.AniListUserId);
        Assert.Equal(user.Id, user.UpdatedBy);
        Assert.Equal(user.Id, Assert.Single(await GetImagesAsync()).UpdatedBy);
    }

    /// <summary>
    /// Every user has a link of their own
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TwoUsersLinkDifferentAccounts()
    {
        RespondAccount("token-1", 7, "Alice");
        RespondAccount("token-2", 8, "Bob");

        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(first));
                Assert.Null((await GetLinkAsync(second)).Account);
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(second));

                Assert.Equal("Alice", (await GetLinkAsync(first)).Account?.UserName);
                Assert.Equal("Bob", (await GetLinkAsync(second)).Account?.UserName);
            }
        }

        Assert.Equal((7, "token-1"), await GetStoredAccountAsync("user-1"));
        Assert.Equal((8, "token-2"), await GetStoredAccountAsync("user-2"));
    }

    /// <summary>
    /// Two users can link the same account, and unlinking one of them does not affect the other
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TwoUsersLinkSameAccount()
    {
        var avatar = RespondAccount("token-1", 7, "Alice");

        RespondAccount("token-2", 7, "Alice");

        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(first));
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(second));

                await UnlinkAsync(first);

                Assert.Null((await GetLinkAsync(first)).Account);

                var account = (await GetLinkAsync(second)).Account;

                Assert.Equal("Alice", account?.UserName);
                Assert.Equal(avatar, await second.GetByteArrayAsync($"/api/covers/{account?.AvatarImageId}", TestContext.Current.CancellationToken));
            }
        }

        Assert.Equal((7, "token-2"), await GetStoredAccountAsync("user-2"));
    }

    /// <summary>
    /// A return with the value of another user is rejected in both directions, so nobody can finish the link of somebody else
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StateOfOtherUserIsRejected()
    {
        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                var (firstState, firstCookie) = await StartAsync(first);
                var (secondState, secondCookie) = await StartAsync(second);

                Assert.Equal(AniListLinkOutcome.InvalidState, await ReturnAsync(firstCookie, secondState));
                Assert.Equal(AniListLinkOutcome.InvalidState, await ReturnAsync(secondCookie, firstState));

                Assert.Null((await GetLinkAsync(first)).Account);
                Assert.Null((await GetLinkAsync(second)).Account);
            }
        }

        Assert.Empty(_oauthServer.Requests);
        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// The access token is stored encrypted, and no response and no log entry contains the token, the code or the client secret
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TokenIsStoredEncryptedAndNeverExposed()
    {
        const string token = "secret-access-token";

        RespondAccount(token, 7, "Alice");

        var texts = new List<string>();

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            using (var response = await client.PostAsync(LinkPath, null, TestContext.Current.CancellationToken))
            {
                texts.Add(response.Headers.ToString());
                texts.Add(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            }

            var (state, cookie) = await StartAsync(client);

            using (var response = await SendReturnAsync(cookie, state))
            {
                Assert.Equal(AniListLinkOutcome.Linked, GetOutcome(response));

                texts.Add(response.Headers.ToString());
                texts.Add(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            }

            foreach (var path in new[] { LinkPath, "/api/account/me", "/api/settings/system", "/api/sync/changes" })
            {
                texts.Add(await client.GetStringAsync(path, TestContext.Current.CancellationToken));
            }
        }

        var user = await GetUserAsync("user-1");

        Assert.NotNull(user.AniListTokenEncrypted);

        texts.Add(user.AniListTokenEncrypted);

        foreach (var entry in _factory?.Logs.Entries ?? [])
        {
            texts.Add(entry.Message);
            texts.Add(entry.Exception?.ToString() ?? string.Empty);
            texts.AddRange(entry.Properties.Values.Select(value => value?.ToString() ?? string.Empty));
        }

        Assert.All(texts,
                   text =>
                   {
                       Assert.DoesNotContain(token, text, StringComparison.Ordinal);
                       Assert.DoesNotContain(Code, text, StringComparison.Ordinal);
                       Assert.DoesNotContain(ClientSecret, text, StringComparison.Ordinal);
                   });
        Assert.Equal((7, token), await GetStoredAccountAsync("user-1"));
        Assert.Equal($"Bearer {token}", Assert.Single(_server.Requests).Headers?["Authorization"].ToString());
    }

    /// <summary>
    /// An avatar that cannot be used does not prevent the link
    /// </summary>
    /// <param name="kind">Reason why the avatar cannot be used</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("failed download")]
    [InlineData("no image")]
    [InlineData("another host")]
    [InlineData("no address")]
    public async Task LinkWithoutUsableAvatarSucceeds(string kind)
    {
        const string url = $"{AvatarAddress}b7.jpg";

        if (kind == "no image")
        {
            _coverServer.Respond(url, "image/jpeg", [1, 2, 3]);
        }
        else if (kind == "failed download")
        {
            _coverServer.RespondStatus(url, HttpStatusCode.InternalServerError);
        }

        RespondAccount("token-1",
                       7,
                       "Alice",
                       kind switch
                       {
                           "another host" => "https://s4.anilist.co.example.com/b7.jpg",
                           "no address" => null,
                           _ => url
                       });

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));

            var account = (await GetLinkAsync(client)).Account;

            Assert.Equal("Alice", account?.UserName);
            Assert.Null(account?.AvatarImageId);
        }

        Assert.Equal(kind is "no image" or "failed download" ? [url] : [], _coverServer.Requests);
        Assert.Empty(await GetImagesAsync());
    }

    /// <summary>
    /// Linking again replaces the account and marks the previous avatar as deleted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LinkingAgainReplacesAccount()
    {
        RespondAccount("token-1", 7, "Alice");
        RespondAccount("token-2", 8, "Bob");

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));

            var previousAvatar = (await GetLinkAsync(client)).Account?.AvatarImageId;

            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));

            var account = (await GetLinkAsync(client)).Account;

            Assert.Equal("Bob", account?.UserName);
            Assert.NotNull(previousAvatar);
            Assert.NotEqual(previousAvatar, account?.AvatarImageId);
            Assert.Equal(account?.AvatarImageId, Assert.Single(await GetImagesAsync()).Id);
        }

        Assert.Equal((8, "token-2"), await GetStoredAccountAsync("user-1"));
    }

    /// <summary>
    /// Unlinking removes everything that belongs to the account and can be repeated
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnlinkRemovesAccount()
    {
        RespondAccount("token-1", 7, "Alice");

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));

            await UnlinkAsync(client);

            Assert.Null((await GetLinkAsync(client)).Account);

            await UnlinkAsync(client);
        }

        var user = await GetUserAsync("user-1");

        Assert.Null(user.AniListUserId);
        Assert.Null(user.AniListUserName);
        Assert.Null(user.AniListAvatarImageId);
        Assert.Null(user.AniListTokenEncrypted);
        Assert.Null(user.AniListTokenExpiresAt);
        Assert.Empty(await GetImagesAsync());
    }

    /// <summary>
    /// Unlinking marks the reading progress of the user as deleted, but not the one of another user with the same account
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnlinkDeletesProgress()
    {
        RespondAccount("token-1", 7, "Alice");
        RespondAccount("token-2", 7, "Alice");

        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(first));
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(second));

                await AddProgressAsync("user-1");
                await AddProgressAsync("user-2");
                await UnlinkAsync(first);
            }
        }

        Assert.Equal([true, true], await GetProgressAsync("user-1"));
        Assert.Equal([false, false], await GetProgressAsync("user-2"));
    }

    /// <summary>
    /// Linking another account marks the reading progress of the previous one as deleted, but not the one of other users
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LinkingOtherAccountDeletesProgress()
    {
        RespondAccount("token-1", 7, "Alice");
        RespondAccount("token-2", 8, "Bob");
        RespondAccount("token-3", 8, "Bob");

        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(first));
                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(second));

                await AddProgressAsync("user-1");
                await AddProgressAsync("user-2");

                Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(first));
            }
        }

        Assert.Equal([true, true], await GetProgressAsync("user-1"));
        Assert.Equal([false, false], await GetProgressAsync("user-2"));
    }

    /// <summary>
    /// Linking the same account again keeps its reading progress
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RenewingLinkKeepsProgress()
    {
        RespondAccount("token-1", 7, "Alice");
        RespondAccount("token-2", 7, "Alice");

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));

            await AddProgressAsync("user-1");

            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));
        }

        Assert.Equal((7, "token-2"), await GetStoredAccountAsync("user-1"));
        Assert.Equal([false, false], await GetProgressAsync("user-1"));
    }

    /// <summary>
    /// If AniList does not issue a token, an existing link stays as it is
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedExchangeKeepsExistingLink()
    {
        RespondAccount("token-1", 7, "Alice");
        _oauthServer.Respond(400, """{ "error": "invalid_request" }""");

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            Assert.Equal(AniListLinkOutcome.Linked, await LinkAsync(client));

            var before = (await GetLinkAsync(client)).Account;

            Assert.Equal(AniListLinkOutcome.Failed, await LinkAsync(client));

            var after = (await GetLinkAsync(client)).Account;

            Assert.NotNull(before?.AvatarImageId);
            Assert.Equal((before.UserName, before.AvatarImageId, before.ExpiresAt), (after?.UserName, after?.AvatarImageId, after?.ExpiresAt));
        }

        Assert.Equal((7, "token-1"), await GetStoredAccountAsync("user-1"));
        Assert.Single(await GetImagesAsync());
    }

    /// <summary>
    /// Every endpoint except the return from AniList requires a signed-in user and the anti-CSRF header
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task LinkEndpointsRequireUserAndCsrfHeader(string method)
    {
        using (var client = CreateClient(true))
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(new HttpMethod(method), LinkPath))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                    Assert.False(response.Headers.Contains(HeaderNames.SetCookie));
                }
            }

            await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

            using (var request = new HttpRequestMessage(new HttpMethod(method), LinkPath))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                }
            }
        }
    }

    /// <summary>
    /// Gets the link of the signed-in user
    /// </summary>
    /// <param name="client">Client of the user</param>
    /// <returns>The link</returns>
    private static async Task<AniListLinkResponse> GetLinkAsync(HttpClient client)
    {
        var link = await client.GetFromJsonAsync<AniListLinkResponse>(LinkPath, TestContext.Current.CancellationToken);

        Assert.NotNull(link);

        return link;
    }

    /// <summary>
    /// Removes the link of the signed-in user
    /// </summary>
    /// <param name="client">Client of the user</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task UnlinkAsync(HttpClient client)
    {
        using (var response = await client.DeleteAsync(LinkPath, TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }

    /// <summary>
    /// Starts a link like the settings page
    /// </summary>
    /// <param name="client">Client of the user</param>
    /// <returns>The value sent to AniList and the cookie with the pending link</returns>
    private static async Task<(string State, string Cookie)> StartAsync(HttpClient client)
    {
        using (var response = await client.PostAsync(LinkPath, null, TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var start = await response.Content.ReadFromJsonAsync<AniListLinkStartResponse>(TestContext.Current.CancellationToken);

            Assert.NotNull(start);

            var cookie = SetCookieHeaderValue.ParseList(response.Headers.GetValues(HeaderNames.SetCookie).ToList())
                                             .Single(cookie => cookie.Name == AniListLinkEndpoints.CookieName);

            return (QueryHelpers.ParseQuery(new Uri(start.AuthorizationUrl).Query)["state"].ToString(), $"{cookie.Name}={cookie.Value}");
        }
    }

    /// <summary>
    /// Gets the outcome a response passes to the settings page
    /// </summary>
    /// <param name="response">Response to the return from AniList</param>
    /// <returns>The outcome</returns>
    private static AniListLinkOutcome GetOutcome(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var location = response.Headers.Location?.OriginalString;

        Assert.NotNull(location);
        Assert.StartsWith("/settings?aniList=", location, StringComparison.Ordinal);

        return Enum.Parse<AniListLinkOutcome>(location["/settings?aniList=".Length..]);
    }

    /// <summary>
    /// Lets AniList answer the next link with an account, whose avatar is served
    /// </summary>
    /// <param name="token">Access token</param>
    /// <param name="id">Identifier of the account</param>
    /// <param name="name">Name of the account</param>
    /// <returns>The avatar</returns>
    private byte[] RespondAccount(string token, int id, string name)
    {
        var url = $"{AvatarAddress}b{id}.jpg";
        var avatar = CoverTestImages.CreateJpeg(64, (byte)id);

        _coverServer.Respond(url, "image/jpeg", avatar);

        RespondAccount(token, id, name, url);

        return avatar;
    }

    /// <summary>
    /// Lets AniList answer the next link with an account
    /// </summary>
    /// <param name="token">Access token</param>
    /// <param name="id">Identifier of the account</param>
    /// <param name="name">Name of the account</param>
    /// <param name="avatarUrl">Address of the avatar, or <see langword="null"/> if there is none</param>
    private void RespondAccount(string token, int id, string name, string? avatarUrl)
    {
        var avatar = avatarUrl == null
                         ? "null"
                         : $"\"{avatarUrl}\"";

        _oauthServer.Respond(200, $$"""{ "token_type": "Bearer", "expires_in": 3600, "access_token": "{{token}}" }""");
        _server.Respond(200, $$$"""{ "data": { "Viewer": { "id": {{{id}}}, "name": "{{{name}}}", "avatar": { "large": {{{avatar}}} } } } }""");
    }

    /// <summary>
    /// Links the account AniList answers with next
    /// </summary>
    /// <param name="client">Client of the user</param>
    /// <returns>The outcome</returns>
    private async Task<AniListLinkOutcome> LinkAsync(HttpClient client)
    {
        var (state, cookie) = await StartAsync(client);

        return await ReturnAsync(cookie, state);
    }

    /// <summary>
    /// Returns from AniList with a code
    /// </summary>
    /// <param name="cookie">Cookie with the pending link</param>
    /// <param name="state">Value returned by AniList</param>
    /// <returns>The outcome</returns>
    private async Task<AniListLinkOutcome> ReturnAsync(string cookie, string state)
    {
        using (var response = await SendReturnAsync(cookie, state))
        {
            return GetOutcome(response);
        }
    }

    /// <summary>
    /// Sends the request of a browser returning from AniList, which contains neither the anti-CSRF header nor the <c>Strict</c> cookie of the sign-in
    /// </summary>
    /// <param name="cookie">Cookie with the pending link</param>
    /// <param name="state">Value returned by AniList</param>
    /// <returns>The response</returns>
    /// <remarks>
    /// The client of a signed-in user would send the cookie of the sign-in, because it does not regard <c>SameSite</c>.
    /// </remarks>
    private async Task<HttpResponseMessage> SendReturnAsync(string cookie, string state)
    {
        using (var client = CreateClient(false))
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, $"/api/anilist/callback?code={Code}&state={state}"))
            {
                request.Headers.Add(HeaderNames.Cookie, cookie);

                return await client.SendAsync(request, TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>
    /// Gets the stored user of a subject
    /// </summary>
    /// <param name="subject">Subject at the OpenID Connect provider</param>
    /// <returns>The user</returns>
    private async Task<AppUser> GetUserAsync(string subject)
    {
        await using (var scope = Application.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .AppUsers
                              .AsNoTracking()
                              .SingleAsync(user => user.KeycloakSubject == subject, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Stores the reading progress of a user for two media
    /// </summary>
    /// <param name="subject">Subject at the OpenID Connect provider</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddProgressAsync(string subject)
    {
        var user = await GetUserAsync(subject);

        await using (var scope = Application.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

            context.ReadingProgress.AddRange(new[] { 1, 2 }.Select(mediaId => new ReadingProgress
                                                                              {
                                                                                  UserId = user.Id,
                                                                                  AniListMediaId = mediaId
                                                                              }));

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Gets whether the reading progress of a user is deleted
    /// </summary>
    /// <param name="subject">Subject at the OpenID Connect provider</param>
    /// <returns>One value per stored progress</returns>
    private async Task<IReadOnlyList<bool>> GetProgressAsync(string subject)
    {
        var user = await GetUserAsync(subject);

        await using (var scope = Application.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .ReadingProgress
                              .IgnoreQueryFilters()
                              .Where(progress => progress.UserId == user.Id)
                              .Select(progress => progress.IsDeleted)
                              .ToListAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Gets the stored account of a user with the decrypted access token
    /// </summary>
    /// <param name="subject">Subject at the OpenID Connect provider</param>
    /// <returns>Identifier of the account and access token</returns>
    private async Task<(int? Id, string Token)> GetStoredAccountAsync(string subject)
    {
        var user = await GetUserAsync(subject);

        Assert.NotNull(user.AniListTokenEncrypted);

        var token = Application.Services
                               .GetRequiredService<IDataProtectionProvider>()
                               .CreateProtector(AniListLinkService.TokenProtectorPurpose)
                               .Unprotect(user.AniListTokenEncrypted);

        return (user.AniListUserId, token);
    }

    /// <summary>
    /// Gets the stored images that are not deleted
    /// </summary>
    /// <returns>The images</returns>
    private async Task<IReadOnlyList<CoverImage>> GetImagesAsync()
    {
        await using (var scope = Application.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .CoverImages
                              .AsNoTracking()
                              .ToListAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Creates a client that does not follow redirects and uses HTTPS
    /// </summary>
    /// <param name="handleCookies">Whether the client keeps cookies like a browser</param>
    /// <returns>The client</returns>
    private HttpClient CreateClient(bool handleCookies)
    {
        return Application.CreateClient(new WebApplicationFactoryClientOptions
                                        {
                                            AllowAutoRedirect = false,
                                            BaseAddress = new Uri("https://localhost"),
                                            HandleCookies = handleCookies
                                        });
    }

    /// <summary>
    /// Creates a client of a signed-in user, which sends the anti-CSRF header
    /// </summary>
    /// <param name="subject">Subject at the OpenID Connect provider</param>
    /// <returns>The client</returns>
    private async Task<HttpClient> CreateSignedInClientAsync(string subject)
    {
        var client = CreateClient(true);

        await BrowserSignIn.SignInAsync(client, _provider, subject, subject);

        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return client;
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        var settings = _provider.CreateSettings();

        settings[SystemSettingKeys.AniListClientId] = "12345";
        settings[SystemSettingKeys.AniListClientSecret] = ClientSecret;

        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), settings);
        _application = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                                                                                            {
                                                                                                _oauthServer.ConfigureOAuthClient(services);
                                                                                                _server.ConfigureClient(services);
                                                                                                _coverServer.ConfigureClient(services);
                                                                                            }));
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_application != null)
        {
            await _application.DisposeAsync();
        }

        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }

        _provider.Dispose();
        _oauthServer.Dispose();
        _server.Dispose();
        _coverServer.Dispose();
    }

    #endregion // IAsyncDisposable
}