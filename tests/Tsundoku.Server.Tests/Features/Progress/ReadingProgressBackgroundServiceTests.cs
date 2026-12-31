using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Tests.Features.AniList;
using Tsundoku.Server.Tests.Infrastructure;

namespace Tsundoku.Server.Tests.Features.Progress;

/// <summary>
/// Tests the hourly synchronization of the reading progress
/// </summary>
[Trait("Category", "Integration")]
public sealed class ReadingProgressBackgroundServiceTests : ReadingProgressTestBase
{
    #region Constants

    /// <summary>
    /// Real time in seconds after which waiting for an effect of the service fails
    /// </summary>
    private const int WaitTimeoutSeconds = 30;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressBackgroundServiceTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ReadingProgressBackgroundServiceTests(PostgreSqlFixture database)
        : base(database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Service under test
    /// </summary>
    private ReadingProgressBackgroundService Service => Services.GetServices<IHostedService>()
                                                                .OfType<ReadingProgressBackgroundService>()
                                                                .Single();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The service synchronizes at startup and then every hour, but not before
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProgressIsSynchronizedHourly()
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();

        Server.RespondList(FakeAniListServer.CreateListEntry(1));
        Server.RespondList(FakeAniListServer.CreateListEntry(1, 2));

        await StartAsync();
        await WaitForProgressAsync(userId, 1);

        Clock.AdvanceSeconds(3599);

        await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);

        Assert.Single(Server.Requests);

        Clock.AdvanceSeconds(1);

        await WaitForProgressAsync(userId, 2);

        Assert.Equal(2, Server.Requests.Count);
    }

    /// <summary>
    /// A failure of one user is logged and does not prevent the synchronization of the others
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedUserDoesNotAffectOthers()
    {
        await CreateSeriesAsync(1);

        var userIds = new[] { await CreateLinkedUserAsync(), await CreateLinkedUserAsync(8) }.Order()
                                                                                             .ToList();

        Server.Respond(400, """{ "data": null, "errors": [{ "message": "Syntax Error" }] }""");
        Server.RespondList(FakeAniListServer.CreateListEntry(1));

        await StartAsync();
        await WaitForProgressAsync(userIds[1], 1);

        Assert.Empty(await GetProgressAsync(userIds[0]));
        Assert.Equal(userIds[0], Assert.Single(GetLogs(LogLevel.Error)));
    }

    /// <summary>
    /// If AniList limits the rate, the run ends, and the next one synchronizes all users
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RateLimitEndsRun()
    {
        await CreateSeriesAsync(1);

        var userIds = new[] { await CreateLinkedUserAsync(), await CreateLinkedUserAsync(8) }.Order()
                                                                                             .ToList();

        Server.RespondTooManyRequests("600");
        Server.RespondList(FakeAniListServer.CreateListEntry(1));

        await StartAsync();
        await WaitUntilAsync(() => Task.FromResult(GetLogs(LogLevel.Warning).Count > 0));

        Assert.Single(Server.Requests);

        Clock.AdvanceSeconds(3600);

        await WaitForProgressAsync(userIds[0], 1);
        await WaitForProgressAsync(userIds[1], 1);

        Assert.Equal(userIds[0], Assert.Single(GetLogs(LogLevel.Warning)));
        Assert.Empty(GetLogs(LogLevel.Error));
        Assert.Equal(3, Server.Requests.Count);
    }

    /// <summary>
    /// Users with an expired link are left out
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExpiredLinksAreSkipped()
    {
        await CreateSeriesAsync(1);

        var expiredId = await CreateLinkedUserAsync();
        var validId = await CreateLinkedUserAsync(8);

        await ChangeUserAsync(expiredId, user => user.AniListTokenExpiresAt = Clock.GetUtcNow());

        Server.RespondList(FakeAniListServer.CreateListEntry(1));

        await StartAsync();
        await WaitForProgressAsync(validId, 1);

        Clock.AdvanceSeconds(3600);

        await Server.WaitForRequestAsync();
        await Server.WaitForRequestAsync();

        Assert.All(Server.Requests, request => Assert.Equal("Bearer token-8", request.Headers?["Authorization"].ToString()));
        Assert.Empty(await GetProgressAsync(expiredId));
    }

    /// <summary>
    /// If the database cannot be reached, the service logs it and continues with the next run
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreachableDatabaseDoesNotStopService()
    {
        await CreateSeriesAsync(1);

        var userId = await CreateLinkedUserAsync();
        var configuration = Services.GetRequiredService<IConfiguration>();
        var connectionString = configuration[ConnectionStringKey];

        Server.RespondList(FakeAniListServer.CreateListEntry(1));
        configuration[ConnectionStringKey] = "Host=localhost;Port=1;Database=tsundoku;Username=tsundoku";

        await StartAsync();
        await WaitUntilAsync(() => Task.FromResult(Logs.Entries.Any(entry => entry.Category == typeof(ReadingProgressBackgroundService).FullName && entry.Level == LogLevel.Error)));

        configuration[ConnectionStringKey] = connectionString;

        Clock.AdvanceSeconds(3600);

        await WaitForProgressAsync(userId, 1);
    }

    /// <summary>
    /// The application starts the service
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ServiceIsStartedByApplication()
    {
        var connectionString = await _database.CreateDatabaseAsync();

        Server.RespondList();

        await using (var factory = new TsundokuApplicationFactory(connectionString))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

                context.AppUsers.Add(new AppUser
                                     {
                                         KeycloakSubject = "user-1",
                                         DisplayName = "User 1",
                                         Culture = "en",
                                         AniListUserId = 7,
                                         AniListTokenEncrypted = scope.ServiceProvider
                                                                      .GetRequiredService<IDataProtectionProvider>()
                                                                      .CreateProtector(AniListLinkService.TokenProtectorPurpose)
                                                                      .Protect("token-of-application"),
                                         AniListTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(1)
                                     });

                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }
        }

        await using (var factory = new TsundokuApplicationFactory(connectionString)
                                   {
                                       IsProgressSyncEnabled = true
                                   })
        {
            await using (var application = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(Server.ConfigureClient)))
            {
                _ = application.Services;

                await Server.WaitForRequestAsync();
            }
        }

        Assert.Equal("Bearer token-of-application", Assert.Single(Server.Requests).Headers?["Authorization"].ToString());
    }

    /// <summary>
    /// Waits until a condition is met
    /// </summary>
    /// <param name="condition">Condition</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(WaitTimeoutSeconds));

            while (await condition() == false)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
            }
        }
    }

    /// <summary>
    /// Starts the service
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task StartAsync()
    {
        return Service.StartAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Waits until a user has progress for a single medium with a number of volumes
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="volumes">Number of volumes</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task WaitForProgressAsync(Guid userId, int volumes)
    {
        return WaitUntilAsync(async () => (await GetProgressAsync(userId)).SingleOrDefault()?.ProgressVolumes == volumes);
    }

    /// <summary>
    /// Gets the users named by the log entries of the service
    /// </summary>
    /// <param name="level">Level of the entries</param>
    /// <returns>Identifiers of the users</returns>
    private IReadOnlyList<Guid> GetLogs(LogLevel level)
    {
        return Logs.Entries
                   .Where(entry => entry.Category == typeof(ReadingProgressBackgroundService).FullName && entry.Level == level)
                   .Select(entry => Assert.IsType<Guid>(entry.Properties["UserId"]))
                   .ToList();
    }

    #endregion // Methods

    #region ReadingProgressTestBase

    /// <inheritdoc/>
    public override async ValueTask DisposeAsync()
    {
        await Service.StopAsync(TestContext.Current.CancellationToken);
        await base.DisposeAsync();
    }

    #endregion // ReadingProgressTestBase
}