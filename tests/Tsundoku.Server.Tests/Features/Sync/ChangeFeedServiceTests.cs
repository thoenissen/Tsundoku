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

        await using (var context = CreateContext(connectionString))
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var hasCommitted = false;
        var interceptor = new AfterFirstQueryInterceptor(async cancellationToken =>
                                                         {
                                                             await AddCollectionAsync(connectionString, cancellationToken);

                                                             hasCommitted = true;
                                                         });

        SyncChangesResponse first;
        SyncChangesResponse second;

        using (var options = new OptionsMonitor<GeneralOptions>(new OptionsFactory<GeneralOptions>([], []), [], new OptionsCache<GeneralOptions>()))
            await using (var context = CreateContext(connectionString, interceptor))
            {
                var service = new ChangeFeedService(context, options);

                first = await service.GetChangesAsync(0, TestContext.Current.CancellationToken);
                second = await service.GetChangesAsync(first.Cursor, TestContext.Current.CancellationToken);
            }

        Assert.True(hasCommitted);
        Assert.Single(first.Series.Concat(second.Series));
        Assert.Single(first.Editions.Concat(second.Editions));
        Assert.Single(first.Volumes.Concat(second.Volumes));
        Assert.Single(first.Orders.Concat(second.Orders));
        Assert.Single(first.OrderItems.Concat(second.OrderItems));
    }

    /// <summary>
    /// Adds a series with an edition, a volume and an order in one transaction
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task AddCollectionAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using (var context = CreateContext(connectionString))
        {
            var series = new Series
                         {
                             Id = Guid.CreateVersion7(),
                             AniListMediaId = 1,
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
    private static TsundokuDbContext CreateContext(string connectionString, AfterFirstQueryInterceptor? interceptor = null)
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

    #endregion // Methods
}