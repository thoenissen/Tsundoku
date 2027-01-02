using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Data.Versioning;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests the consistency of the change feed
/// </summary>
[Trait("Category", "Integration")]
public sealed class ChangeFeedServiceTests : IClassFixture<PostgreSqlFixture>
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeFeedServiceTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ChangeFeedServiceTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A change committed while the feed is read is returned completely by the first or the second pull
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FeedReadsOneSnapshot()
    {
        var connectionString = await _database.CreateDatabaseAsync();

        await MigrateAsync(connectionString);

        var hasCommitted = false;
        var interceptor = new AfterQueryInterceptor("series",
                                                    async cancellationToken =>
                                                    {
                                                        await AddCollectionAsync(connectionString, cancellationToken);

                                                        hasCommitted = true;
                                                    });

        SyncChangesResponse first;
        SyncChangesResponse second;

        using (var options = CreateOptions())
            await using (var context = CreateContext(connectionString, interceptor))
            {
                var service = new ChangeFeedService(context, options);

                first = await service.GetChangesAsync(0, null, TestContext.Current.CancellationToken);
                second = await service.GetChangesAsync(first.Cursor, first.DatabaseId, TestContext.Current.CancellationToken);
            }

        Assert.True(hasCommitted);
        Assert.Single(first.Series.Concat(second.Series));
        Assert.Single(first.Editions.Concat(second.Editions));
        Assert.Single(first.Volumes.Concat(second.Volumes));
        Assert.Single(first.Orders.Concat(second.Orders));
        Assert.Single(first.OrderItems.Concat(second.OrderItems));
    }

    /// <summary>
    /// The identifier of a database is the same for every request and differs from the one of another database of the same server
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DatabaseIsIdentified()
    {
        var connectionString = await CreateCollectionAsync();
        var otherConnectionString = await CreateCollectionAsync();

        var first = await GetChangesAsync(connectionString, 0);
        var second = await GetChangesAsync(connectionString, 0);
        var other = await GetChangesAsync(otherConnectionString, 0);

        Assert.NotEmpty(first.DatabaseId);
        Assert.Equal(first.DatabaseId, second.DatabaseId);
        Assert.NotEqual(first.DatabaseId, other.DatabaseId);
    }

    /// <summary>
    /// A cursor of another database returns the whole collection, also if the change sequence has already passed the cursor
    /// </summary>
    /// <param name="distance">Distance of the cursor to the one of the database</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(10)]
    public async Task CursorOfOtherDatabaseReturnsCollection(int distance)
    {
        var connectionString = await CreateCollectionAsync();
        var otherConnectionString = await CreateCollectionAsync();

        var current = await GetChangesAsync(connectionString, 0);
        var other = await GetChangesAsync(otherConnectionString, 0);

        AssertCollection(current, await GetChangesAsync(connectionString, current.Cursor + distance, other.DatabaseId));
    }

    /// <summary>
    /// A cursor the change sequence of the same database has not reached returns the whole collection, with or without the identifier
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CursorAheadOfSequenceReturnsCollection()
    {
        var connectionString = await CreateCollectionAsync();
        var current = await GetChangesAsync(connectionString, 0);

        AssertCollection(current, await GetChangesAsync(connectionString, current.Cursor + 1, current.DatabaseId));
        AssertCollection(current, await GetChangesAsync(connectionString, current.Cursor + 1));
    }

    /// <summary>
    /// A cursor of the database returns only later changes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CurrentCursorReturnsOnlyChanges()
    {
        var connectionString = await CreateCollectionAsync();
        var complete = await GetChangesAsync(connectionString, 0);
        var unchanged = await GetChangesAsync(connectionString, complete.Cursor, complete.DatabaseId);

        Assert.True(complete.IsComplete);
        Assert.False(unchanged.IsComplete);
        Assert.Empty(unchanged.Series);
        Assert.Equal(complete.Cursor, unchanged.Cursor);

        await AddCollectionAsync(connectionString, TestContext.Current.CancellationToken, 2);

        var changed = await GetChangesAsync(connectionString, complete.Cursor, complete.DatabaseId);

        Assert.False(changed.IsComplete);
        Assert.Equal(2, Assert.Single(changed.Series).AniListMediaId);
        Assert.True(changed.Cursor > complete.Cursor);
    }

    /// <summary>
    /// Checks that a response contains the whole collection
    /// </summary>
    /// <param name="expected">Response to a request without a cursor</param>
    /// <param name="actual">Response to check</param>
    private static void AssertCollection(SyncChangesResponse expected, SyncChangesResponse actual)
    {
        Assert.True(actual.IsComplete);
        Assert.Equal(Assert.Single(expected.Series), Assert.Single(actual.Series));
        Assert.Equal(Assert.Single(expected.OrderItems), Assert.Single(actual.OrderItems));
        Assert.Equal(expected.Cursor, actual.Cursor);
        Assert.Equal(expected.DatabaseId, actual.DatabaseId);
    }

    /// <summary>
    /// Creates the options of the feed with their default values
    /// </summary>
    /// <returns>The options</returns>
    private static OptionsMonitor<GeneralOptions> CreateOptions()
    {
        return new OptionsMonitor<GeneralOptions>(new OptionsFactory<GeneralOptions>([], []), [], new OptionsCache<GeneralOptions>());
    }

    /// <summary>
    /// Gets the changes with a context of its own, like every request
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <param name="since">Cursor</param>
    /// <param name="databaseId">Identifier of the database the cursor belongs to</param>
    /// <returns>The changes</returns>
    private static async Task<SyncChangesResponse> GetChangesAsync(string connectionString, long since, string? databaseId = null)
    {
        using (var options = CreateOptions())
            await using (var context = CreateContext(connectionString))
            {
                return await new ChangeFeedService(context, options).GetChangesAsync(since, databaseId, TestContext.Current.CancellationToken);
            }
    }

    /// <summary>
    /// Creates the tables of a database
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task MigrateAsync(string connectionString)
    {
        await using (var context = CreateContext(connectionString))
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Adds a series with an edition, a volume and an order in one transaction
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <param name="aniListMediaId">Identifier of the medium of the series on AniList</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task AddCollectionAsync(string connectionString, CancellationToken cancellationToken, int aniListMediaId = 1)
    {
        await using (var context = CreateContext(connectionString))
        {
            var series = new Series
                         {
                             Id = Guid.CreateVersion7(),
                             AniListMediaId = aniListMediaId,
                             Type = SeriesType.Manga,
                             TitleRomaji = "Series"
                         };

            var edition = new Edition
                          {
                              Id = Guid.CreateVersion7(),
                              SeriesId = series.Id,
                              Name = "Edition",
                              Language = EditionLanguage.De
                          };

            var volume = new Volume
                         {
                             Id = Guid.CreateVersion7(),
                             EditionId = edition.Id,
                             Number = 1
                         };

            var order = new Order
                        {
                            Id = Guid.CreateVersion7(),
                            Shop = "Shop",
                            OrderDate = new DateOnly(2026, 12, 1)
                        };

            context.Series.Add(series);
            context.Editions.Add(edition);
            context.Volumes.Add(volume);
            context.Orders.Add(order);
            context.OrderItems.Add(new OrderItem
                                   {
                                       Id = Guid.CreateVersion7(),
                                       OrderId = order.Id,
                                       VolumeId = volume.Id
                                   });

            await context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Creates a database context
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <param name="interceptor">Additional interceptor</param>
    /// <returns>The context</returns>
    private static TsundokuDbContext CreateContext(string connectionString, AfterQueryInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<TsundokuDbContext>();

        builder.UseTsundokuDatabase(connectionString)
               .AddInterceptors(new VersioningInterceptor(TimeProvider.System, new FixedAuditUserProvider()));

        if (interceptor != null)
        {
            builder.AddInterceptors(interceptor);
        }

        return new TsundokuDbContext(builder.Options);
    }

    /// <summary>
    /// Creates a database with a collection
    /// </summary>
    /// <returns>Connection string of the database</returns>
    private async Task<string> CreateCollectionAsync()
    {
        var connectionString = await _database.CreateDatabaseAsync();

        await MigrateAsync(connectionString);
        await AddCollectionAsync(connectionString, TestContext.Current.CancellationToken);

        return connectionString;
    }

    #endregion // Methods
}