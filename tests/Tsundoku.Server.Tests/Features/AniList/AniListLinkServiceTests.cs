using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Features.Account;
using Tsundoku.Server.Tests.Features.Covers;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the time limits of <see cref="AniListLinkService"/> and its handling of simultaneous changes against a database
/// </summary>
[Trait("Category", "Integration")]
public sealed class AniListLinkServiceTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Address of the avatar on AniList
    /// </summary>
    private const string AvatarUrl = "https://s4.anilist.co/file/anilistcdn/user/avatar/large/b7.jpg";

    /// <summary>
    /// Configuration key of the connection string
    /// </summary>
    private const string ConnectionStringKey = $"ConnectionStrings:{DatabaseServiceCollectionExtensions.ConnectionStringName}";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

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
    /// Clock of the service
    /// </summary>
    private readonly TimerRecordingTimeProvider _timeProvider = new();

    /// <summary>
    /// Action to run before the link is saved for the first time
    /// </summary>
    private Func<CancellationToken, Task>? _beforeFirstSave;

    /// <summary>
    /// Services of the application
    /// </summary>
    private ServiceProvider? _services;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListLinkServiceTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public AniListLinkServiceTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Services of the application
    /// </summary>
    private ServiceProvider Services => _services ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// If AniList does not provide the account in time, an existing link stays as it is
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExceededTimeLimitKeepsExistingLink()
    {
        var userId = await CreateLinkedUserAsync();
        var before = await GetUserAsync(userId);

        _oauthServer.HoldResponse();

        var completion = CompleteAsync(userId);

        await _oauthServer.WaitForRequestAsync();

        _timeProvider.AdvanceSeconds(60);

        Assert.Equal(AniListLinkOutcome.Failed, await completion);

        var after = await GetUserAsync(userId);

        Assert.Equal((before.AniListUserId, before.AniListUserName, before.AniListAvatarImageId, before.AniListTokenEncrypted, before.AniListTokenExpiresAt, before.Version),
                     (after.AniListUserId, after.AniListUserName, after.AniListAvatarImageId, after.AniListTokenEncrypted, after.AniListTokenExpiresAt, after.Version));
        Assert.Equal(before.AniListAvatarImageId, Assert.Single(await GetImagesAsync()).Id);
    }

    /// <summary>
    /// If the avatar is not provided in time, the account is linked without it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SlowAvatarIsLeftOut()
    {
        var userId = await CreateLinkedUserAsync();

        _oauthServer.Respond(200, """{ "access_token": "access-token", "expires_in": 3600 }""");
        _server.Respond(200, $$$"""{ "data": { "Viewer": { "id": 7, "name": "Alice", "avatar": { "large": "{{{AvatarUrl}}}" } } } }""");
        _coverServer.HoldResponses();

        var completion = CompleteAsync(userId);

        await _coverServer.WaitForRequestAsync();

        _timeProvider.AdvanceSeconds(9);

        Assert.False(completion.IsCompleted);

        _timeProvider.AdvanceSeconds(1);

        Assert.Equal(AniListLinkOutcome.Linked, await completion);

        var user = await GetUserAsync(userId);

        Assert.Equal((7, "Alice", null), (user.AniListUserId, user.AniListUserName, user.AniListAvatarImageId));
        Assert.Empty(await GetImagesAsync());
    }

    /// <summary>
    /// If the user is changed at the same time and the database aborts the link because of a deadlock, the link is repeated and both changes are stored
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LinkIsRepeatedAfterDeadlock()
    {
        var userId = await CreateLinkedUserAsync();
        var update = new CompetingUserUpdate(Services.GetRequiredService<IConfiguration>()[ConnectionStringKey] ?? string.Empty, userId);

        _beforeFirstSave = update.StartAsync;

        _oauthServer.Respond(200, """{ "access_token": "access-token", "expires_in": 3600 }""");
        _server.Respond(200, $$$"""{ "data": { "Viewer": { "id": 7, "name": "Alice", "avatar": { "large": "{{{AvatarUrl}}}" } } } }""");
        _coverServer.Respond(AvatarUrl, "image/jpeg", CoverTestImages.CreateJpeg());

        Assert.Equal(AniListLinkOutcome.Linked, await CompleteAsync(userId));

        await update.Completion;

        var user = await GetUserAsync(userId);

        Assert.Equal((7, "Alice", "de", 3), (user.AniListUserId, user.AniListUserName, user.Culture, user.Version));
        Assert.Equal(user.AniListAvatarImageId, Assert.Single(await GetImagesAsync()).Id);
    }

    /// <summary>
    /// Completes a link of a user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns>The outcome</returns>
    private async Task<AniListLinkOutcome> CompleteAsync(Guid userId)
    {
        var link = new AniListPendingLink
                   {
                       State = "state",
                       UserId = userId,
                       RedirectUrl = "https://app.example.com/api/anilist/callback",
                       ExpiresAt = _timeProvider.GetUtcNow().AddMinutes(15)
                   };

        await using (var scope = Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<AniListLinkService>()
                              .CompleteAsync(link, "code", TestContext.Current.CancellationToken)
                              .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Stores a user with a linked account
    /// </summary>
    /// <returns>Identifier of the user</returns>
    private async Task<Guid> CreateLinkedUserAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();
            var avatar = new CoverImage
                         {
                             ContentType = "image/jpeg",
                             Data = CoverTestImages.CreateJpeg()
                         };

            context.CoverImages.Add(avatar);

            var user = new AppUser
                       {
                           KeycloakSubject = "user-1",
                           DisplayName = "User 1",
                           Culture = "en",
                           AniListUserId = 1,
                           AniListUserName = "Previous",
                           AniListAvatarImageId = avatar.Id,
                           AniListTokenEncrypted = "previous-token",
                           AniListTokenExpiresAt = _timeProvider.GetUtcNow().AddDays(1)
                       };

            context.AppUsers.Add(user);

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            return user.Id;
        }
    }

    /// <summary>
    /// Gets a stored user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns>The user</returns>
    private async Task<AppUser> GetUserAsync(Guid userId)
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .AppUsers
                              .AsNoTracking()
                              .SingleAsync(user => user.Id == userId, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Gets the stored images that are not deleted
    /// </summary>
    /// <returns>The images</returns>
    private async Task<IReadOnlyList<CoverImage>> GetImagesAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .CoverImages
                              .AsNoTracking()
                              .ToListAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new(ConnectionStringKey, await _database.CreateDatabaseAsync())])
                                                      .Build();
        var services = new ServiceCollection();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<TimeProvider>(_timeProvider);
        services.AddLogging();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.Configure<AniListOptions>(options =>
                                           {
                                               options.ClientId = "12345";
                                               options.ClientSecret = "anilist-client-secret";
                                           });
        services.AddTsundokuDatabase();
        services.ConfigureDbContext<TsundokuDbContext>(options =>
                                                       {
                                                           if (_beforeFirstSave != null)
                                                           {
                                                               options.AddInterceptors(new BeforeFirstSaveInterceptor(_beforeFirstSave));
                                                           }
                                                       });
        services.AddTsundokuCovers();
        services.AddTsundokuAniList();
        _oauthServer.ConfigureOAuthClient(services);
        _server.ConfigureClient(services);
        _coverServer.ConfigureClient(services);

        _services = services.BuildServiceProvider();

        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider
                       .GetRequiredService<TsundokuDbContext>()
                       .Database
                       .MigrateAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // Ends a response that is held back, for which disposing the services would otherwise wait.
        _oauthServer.Dispose();
        _server.Dispose();

        if (_services != null)
        {
            await _services.DisposeAsync();
        }

        _coverServer.Dispose();
    }

    #endregion // IAsyncDisposable
}