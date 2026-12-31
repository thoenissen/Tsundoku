using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Tests.Features.AniList;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Server.Tests.Infrastructure.Logging;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Server.Tests.Features.Progress;

/// <summary>
/// Base class of the tests that synchronize the reading progress with a stubbed AniList and a controllable clock
/// </summary>
public abstract class ReadingProgressTestBase : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Configuration key of the connection string
    /// </summary>
    protected const string ConnectionStringKey = $"ConnectionStrings:{DatabaseServiceCollectionExtensions.ConnectionStringName}";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// Services of the application
    /// </summary>
    private ServiceProvider? _services;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressTestBase"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    protected ReadingProgressTestBase(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Stubbed GraphQL API of AniList
    /// </summary>
    protected FakeAniListServer Server { get; } = new();

    /// <summary>
    /// Clock of the application
    /// </summary>
    protected TimerRecordingTimeProvider Clock { get; } = new();

    /// <summary>
    /// Log entries written by the application
    /// </summary>
    protected CapturingLoggerProvider Logs { get; } = new();

    /// <summary>
    /// Services of the application
    /// </summary>
    protected ServiceProvider Services => _services ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Runs an action with a database context of its own
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="action">Action</param>
    /// <returns>The result of the action</returns>
    protected async Task<TResult> UseContextAsync<TResult>(Func<TsundokuDbContext, Task<TResult>> action)
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            return await action(scope.ServiceProvider.GetRequiredService<TsundokuDbContext>());
        }
    }

    /// <summary>
    /// Adds series to the collection
    /// </summary>
    /// <param name="mediaIds">Identifiers of their media on AniList</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    protected Task CreateSeriesAsync(params int[] mediaIds)
    {
        return UseContextAsync(context =>
                               {
                                   context.Series.AddRange(mediaIds.Select(mediaId => new Series
                                                                                      {
                                                                                          AniListMediaId = mediaId,
                                                                                          Type = SeriesType.Manga,
                                                                                          TitleRomaji = $"Series {mediaId}"
                                                                                      }));

                                   return context.SaveChangesAsync(TestContext.Current.CancellationToken);
                               });
    }

    /// <summary>
    /// Marks a series as deleted
    /// </summary>
    /// <param name="mediaId">Identifier of its medium on AniList</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    protected Task DeleteSeriesAsync(int mediaId)
    {
        return UseContextAsync(async context =>
                               {
                                   context.Series.Remove(await context.Series.SingleAsync(series => series.AniListMediaId == mediaId, TestContext.Current.CancellationToken));

                                   return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                               });
    }

    /// <summary>
    /// Stores a user with a link that is valid for a day
    /// </summary>
    /// <param name="aniListUserId">Identifier of the account on AniList</param>
    /// <returns>Identifier of the user</returns>
    protected Task<Guid> CreateLinkedUserAsync(int aniListUserId = 7)
    {
        return UseContextAsync(async context =>
                               {
                                   var user = new AppUser
                                              {
                                                  KeycloakSubject = Guid.NewGuid().ToString(),
                                                  DisplayName = "User",
                                                  Culture = "en",
                                                  AniListUserId = aniListUserId,
                                                  AniListUserName = "Account",
                                                  AniListTokenEncrypted = Protect($"token-{aniListUserId}"),
                                                  AniListTokenExpiresAt = Clock.GetUtcNow().AddDays(1)
                                              };

                                   context.AppUsers.Add(user);

                                   await context.SaveChangesAsync(TestContext.Current.CancellationToken);

                                   return user.Id;
                               });
    }

    /// <summary>
    /// Changes a stored user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="change">Change</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    protected Task ChangeUserAsync(Guid userId, Action<AppUser> change)
    {
        return UseContextAsync(async context =>
                               {
                                   change(await context.AppUsers.SingleAsync(user => user.Id == userId, TestContext.Current.CancellationToken));

                                   return await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                               });
    }

    /// <summary>
    /// Gets a stored user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns>The user</returns>
    protected Task<AppUser> GetUserAsync(Guid userId)
    {
        return UseContextAsync(context => context.AppUsers.SingleAsync(user => user.Id == userId, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Gets the stored progress of a user that is not deleted
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns>The progress ordered by the medium</returns>
    protected Task<List<ReadingProgress>> GetProgressAsync(Guid userId)
    {
        return UseContextAsync(context => context.ReadingProgress
                                                 .Where(progress => progress.UserId == userId)
                                                 .OrderBy(progress => progress.AniListMediaId)
                                                 .ToListAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Encrypts an access token like the link does
    /// </summary>
    /// <param name="token">Access token</param>
    /// <returns>The encrypted token</returns>
    protected string Protect(string token)
    {
        return Services.GetRequiredService<IDataProtectionProvider>()
                       .CreateProtector(AniListLinkService.TokenProtectorPurpose)
                       .Protect(token);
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
        services.AddSingleton<TimeProvider>(Clock);
        services.AddLogging(logging => logging.AddProvider(Logs));
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddTsundokuDatabase();
        services.AddTsundokuCovers();
        services.AddTsundokuAniList();
        services.AddTsundokuReadingProgress();
        Server.ConfigureClient(services);

        _services = services.BuildServiceProvider();

        await UseContextAsync(async context =>
                              {
                                  await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

                                  return true;
                              });
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public virtual async ValueTask DisposeAsync()
    {
        // Ends a response that is held back, for which disposing the services would otherwise wait.
        Server.Dispose();

        if (_services != null)
        {
            await _services.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    #endregion // IAsyncDisposable
}