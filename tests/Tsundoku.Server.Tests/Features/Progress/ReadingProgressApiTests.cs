using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Tests.Features.AniList;
using Tsundoku.Server.Tests.Features.Sync;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Server.Tests.Features.Progress;

/// <summary>
/// Tests the manual synchronization of the reading progress within the whole application
/// </summary>
[Trait("Category", "Integration")]
public sealed class ReadingProgressApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path of the manual synchronization
    /// </summary>
    private const string SyncPath = "/api/anilist/sync";

    /// <summary>
    /// Access token of the linked accounts
    /// </summary>
    private const string Token = "secret-access-token";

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
    /// Stubbed GraphQL API of AniList
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Responses of the server under test
    /// </summary>
    private readonly List<string> _responses = [];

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
    /// Initializes a new instance of the <see cref="ReadingProgressApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ReadingProgressApiTests(PostgreSqlFixture database)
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
    /// Progress synchronized by one user is pulled by the clients of all users
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProgressReachesClient()
    {
        _server.RespondList(FakeAniListServer.CreateListEntry(1, 2, 14));

        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                var userId = await LinkAsync("user-1");

                await CreateSeriesAsync(1);

                Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(first)).StatusCode);

                foreach (var client in new[] { first, second })
                {
                    var store = new CollectionStore();

                    await new SyncService(new SyncClient(client), store, new LocalStore(new NoStorageJSRuntime())).PullAsync();

                    var progress = Assert.Single(store.GetReadingProgress());

                    Assert.Equal((userId, 1, 2, 14, ReadingListStatus.Current), (progress.UserId, progress.AniListMediaId, progress.ProgressVolumes, progress.ProgressChapters, progress.ListStatus));

                    _responses.Add(await client.GetStringAsync("/api/sync/changes", TestContext.Current.CancellationToken));
                }

                Assert.Equal(userId, await UseContextAsync(context => context.ReadingProgress.Select(progress => progress.UpdatedBy).SingleAsync(TestContext.Current.CancellationToken)));
            }
        }

        AssertTokenIsNotExposed();
    }

    /// <summary>
    /// Two users with different progress on AniList see different read states of the same volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UsersHaveDifferentReadStates()
    {
        _server.RespondList(FakeAniListServer.CreateListEntry(1, 2));
        _server.RespondList(FakeAniListServer.CreateListEntry(1));

        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                var firstUserId = await LinkAsync("user-1");
                var secondUserId = await LinkAsync("user-2");

                await CreateSeriesAsync(1);
                await CreateVolumeAsync(2);

                Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(first)).StatusCode);
                Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(second)).StatusCode);

                var store = new CollectionStore();

                await new SyncService(new SyncClient(first), store, new LocalStore(new NoStorageJSRuntime())).PullAsync();

                var states = new VolumeReadStates(store, Assert.Single(store.GetSeries())).GetStates(Assert.Single(store.GetVolumes()));

                Assert.Equal([(firstUserId, ReadState.Read), (secondUserId, ReadState.CurrentlyReading)], states.Select(state => (state.User.Id, state.State)));
            }
        }
    }

    /// <summary>
    /// A second manual synchronization within a minute is refused without a request to AniList, which does not affect other users
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecondManualSyncIsThrottled()
    {
        _server.RespondList();

        using (var first = await CreateSignedInClientAsync("user-1"))
        {
            using (var second = await CreateSignedInClientAsync("user-2"))
            {
                await LinkAsync("user-1");
                await LinkAsync("user-2");

                Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(first)).StatusCode);

                var (statusCode, retryAfter) = await SyncAsync(first);

                Assert.Equal(HttpStatusCode.TooManyRequests, statusCode);
                Assert.NotNull(retryAfter);
                Assert.InRange(retryAfter.Value, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
                Assert.Single(_server.Requests);

                Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(second)).StatusCode);
            }
        }
    }

    /// <summary>
    /// Without a link the synchronization is refused, and it is possible right after linking
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SyncWithoutLinkIsRefused()
    {
        _server.RespondList();

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            Assert.Equal(HttpStatusCode.Conflict, (await SyncAsync(client)).StatusCode);
            Assert.Empty(_server.Requests);

            await LinkAsync("user-1");

            Assert.Equal(HttpStatusCode.NoContent, (await SyncAsync(client)).StatusCode);
        }
    }

    /// <summary>
    /// If AniList rejects the token, the link is shown as expired
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedTokenIsShownAsExpired()
    {
        _server.Respond(401, string.Empty);

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            await LinkAsync("user-1");

            Assert.Equal(HttpStatusCode.Conflict, (await SyncAsync(client)).StatusCode);

            var link = await client.GetFromJsonAsync<AniListLinkResponse>("/api/anilist/link", TestContext.Current.CancellationToken);

            Assert.NotNull(link?.Account);
            Assert.True(link.Account.ExpiresAt <= DateTimeOffset.UtcNow);

            Assert.Equal(HttpStatusCode.Conflict, (await SyncAsync(client)).StatusCode);
        }

        Assert.Single(_server.Requests);
        AssertTokenIsNotExposed();
    }

    /// <summary>
    /// A rate limit and any other failure of AniList are reported like the ones of a search
    /// </summary>
    /// <param name="statusCode">Status code AniList answers with</param>
    /// <param name="expected">Expected status code</param>
    /// <param name="expectedSeconds">Expected value of the header <c>Retry-After</c></param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404, HttpStatusCode.BadGateway, null)]
    [InlineData(429, HttpStatusCode.ServiceUnavailable, 300)]
    public async Task FailureOfAniListIsReported(int statusCode, HttpStatusCode expected, int? expectedSeconds)
    {
        _server.Respond(statusCode, string.Empty, ("Retry-After", "300"));

        using (var client = await CreateSignedInClientAsync("user-1"))
        {
            await LinkAsync("user-1");

            var response = await SyncAsync(client);

            Assert.Equal((expected, expectedSeconds), (response.StatusCode, (int?)response.RetryAfter?.TotalSeconds));
        }

        AssertTokenIsNotExposed();
    }

    /// <summary>
    /// The synchronization requires a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnonymousSyncIsRefused()
    {
        using (var client = CreateClient())
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await SyncAsync(client)).StatusCode);
        }
    }

    /// <summary>
    /// Requests a manual synchronization
    /// </summary>
    /// <param name="client">Client of the user</param>
    /// <returns>Status code and the header <c>Retry-After</c> of the response</returns>
    private async Task<(HttpStatusCode StatusCode, TimeSpan? RetryAfter)> SyncAsync(HttpClient client)
    {
        using (var response = await client.PostAsync(SyncPath, null, TestContext.Current.CancellationToken))
        {
            _responses.Add(response.Headers.ToString());
            _responses.Add(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

            return (response.StatusCode, response.Headers.RetryAfter?.Delta);
        }
    }

    /// <summary>
    /// Asserts that neither a response nor a log entry contains the access token
    /// </summary>
    private void AssertTokenIsNotExposed()
    {
        var entries = _factory?.Logs.Entries ?? [];

        Assert.NotEmpty(entries);
        Assert.All(_responses.Concat(entries.SelectMany(entry => entry.Properties
                                                                      .Values
                                                                      .Select(value => value?.ToString() ?? string.Empty)
                                                                      .Append(entry.Message)
                                                                      .Append(entry.Exception?.ToString() ?? string.Empty))),
                   text => Assert.DoesNotContain(Token, text, StringComparison.Ordinal));
        Assert.All(_server.Requests, request => Assert.Equal($"Bearer {Token}", request.Headers?["Authorization"].ToString()));
    }

    /// <summary>
    /// Links a user with an AniList account
    /// </summary>
    /// <param name="subject">Subject at the OpenID Connect provider</param>
    /// <returns>Identifier of the user</returns>
    private Task<Guid> LinkAsync(string subject)
    {
        var protector = Application.Services
                                   .GetRequiredService<IDataProtectionProvider>()
                                   .CreateProtector(AniListLinkService.TokenProtectorPurpose);

        return UseContextAsync(async context =>
                               {
                                   var user = await context.AppUsers.SingleAsync(user => user.KeycloakSubject == subject, TestContext.Current.CancellationToken);

                                   user.AniListUserId = 7;
                                   user.AniListUserName = "Account";
                                   user.AniListTokenEncrypted = protector.Protect(Token);
                                   user.AniListTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(1);

                                   await context.SaveChangesAsync(TestContext.Current.CancellationToken);

                                   return user.Id;
                               });
    }

    /// <summary>
    /// Adds a series to the collection
    /// </summary>
    /// <param name="mediaId">Identifier of its medium on AniList</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task CreateSeriesAsync(int mediaId)
    {
        return UseContextAsync(context =>
                               {
                                   context.Series.Add(new Series
                                                      {
                                                          AniListMediaId = mediaId,
                                                          Type = SeriesType.Manga,
                                                          TitleRomaji = "Series"
                                                      });

                                   return context.SaveChangesAsync(TestContext.Current.CancellationToken);
                               });
    }

    /// <summary>
    /// Adds a volume with an edition to the only series of the collection
    /// </summary>
    /// <param name="number">Number of the volume</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task CreateVolumeAsync(decimal number)
    {
        return UseContextAsync(async context =>
                               {
                                   var edition = new Edition
                                                 {
                                                     Id = Guid.CreateVersion7(),
                                                     SeriesId = await context.Series.Select(series => series.Id).SingleAsync(TestContext.Current.CancellationToken),
                                                     Name = "Edition",
                                                     Language = EditionLanguage.De
                                                 };

                                   context.Editions.Add(edition);
                                   context.Volumes.Add(new Volume
                                                       {
                                                           EditionId = edition.Id,
                                                           Number = number
                                                       });

                                   return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                               });
    }

    /// <summary>
    /// Runs an action with the database context of the server
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="action">Action</param>
    /// <returns>The result of the action</returns>
    private async Task<TResult> UseContextAsync<TResult>(Func<TsundokuDbContext, Task<TResult>> action)
    {
        await using (var scope = Application.Services.CreateAsyncScope())
        {
            return await action(scope.ServiceProvider.GetRequiredService<TsundokuDbContext>());
        }
    }

    /// <summary>
    /// Creates a client that keeps cookies and sends the anti-CSRF header
    /// </summary>
    /// <returns>The client without a signed-in user</returns>
    private HttpClient CreateClient()
    {
        var client = Application.CreateClient(new WebApplicationFactoryClientOptions
                                              {
                                                  AllowAutoRedirect = false,
                                                  BaseAddress = new Uri("https://localhost"),
                                                  HandleCookies = true
                                              });

        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return client;
    }

    /// <summary>
    /// Creates a client of a signed-in user
    /// </summary>
    /// <param name="subject">Subject at the OpenID Connect provider</param>
    /// <returns>The client</returns>
    private async Task<HttpClient> CreateSignedInClientAsync(string subject)
    {
        var client = CreateClient();

        await BrowserSignIn.SignInAsync(client, _provider, subject, subject);

        return client;
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), _provider.CreateSettings());
        _application = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(_server.ConfigureClient));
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
        _server.Dispose();
    }

    #endregion // IAsyncDisposable
}