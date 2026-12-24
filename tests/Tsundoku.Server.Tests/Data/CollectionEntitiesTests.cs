using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Tests.Data.Versioning;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Data;

/// <summary>
/// Tests that the entities of the collection are stored and that the database enforces their uniqueness
/// </summary>
[Trait("Category", "Integration")]
public sealed class CollectionEntitiesTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// ISBN used by the tests
    /// </summary>
    private const string Isbn = "9783161484100";

    /// <summary>
    /// AniList media ID used by the tests
    /// </summary>
    private const int AniListMediaId = 1;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// Options of the contexts used by the test
    /// </summary>
    private DbContextOptions<TsundokuDbContext>? _options;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionEntitiesTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public CollectionEntitiesTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Every field of a series, an edition, a volume, a cover image, an order and an order item is stored and loaded unchanged
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CollectionIsStoredAndLoaded()
    {
        var coverImage = new CoverImage
                         {
                             Id = Guid.CreateVersion7(),
                             ContentType = "image/png",
                             Data = [0, 1, 127, 128, 255],
                             Source = "https://example.com/cover.png"
                         };

        var series = new Series
                     {
                         Id = Guid.CreateVersion7(),
                         AniListMediaId = AniListMediaId,
                         Type = SeriesType.LightNovel,
                         TitleRomaji = "Romaji title",
                         TitleEnglish = "English title",
                         TitleNative = "\u7A4D\u3093\u8AAD",
                         CoverImageId = coverImage.Id,
                         AniListVolumeCount = 12,
                         PublicationStatus = PublicationStatus.Hiatus
                     };

        var edition = new Edition
                      {
                          Id = Guid.CreateVersion7(),
                          SeriesId = series.Id,
                          Name = "English edition",
                          Language = EditionLanguage.En,
                          Publisher = "Publisher",
                          IsSpecialEdition = true
                      };

        var volume = new Volume
                     {
                         Id = Guid.CreateVersion7(),
                         EditionId = edition.Id,
                         Number = 2.5m,
                         Label = "Side stories",
                         Isbn = Isbn,
                         ReleaseDate = new DateOnly(2026, 12, 15),
                         ListPrice = 12.99m,
                         CoverImageId = coverImage.Id,
                         Status = VolumeStatus.Received,
                         ReceivedAt = new DateTimeOffset(2026, 12, 16, 9, 30, 0, TimeSpan.Zero)
                     };

        var order = new Order
                    {
                        Id = Guid.CreateVersion7(),
                        Shop = "Shop",
                        OrderDate = new DateOnly(2026, 12, 1),
                        Url = "https://example.com/orders/1",
                        OrderNumber = "A-1"
                    };

        var orderItem = new OrderItem
                        {
                            Id = Guid.CreateVersion7(),
                            OrderId = order.Id,
                            VolumeId = volume.Id,
                            Price = 12.99m,
                            ExpectedDeliveryDate = new DateOnly(2026, 12, 15),
                            IsCancelled = true,
                            DeliveredAt = new DateTimeOffset(2026, 12, 16, 9, 30, 0, TimeSpan.Zero)
                        };

        await AddAsync(orderItem, order, volume, edition, series, coverImage);

        await using (var context = CreateContext())
        {
            var storedCoverImage = await context.CoverImages.SingleAsync(TestContext.Current.CancellationToken);
            var storedSeries = await context.Series.SingleAsync(TestContext.Current.CancellationToken);
            var storedEdition = await context.Editions.SingleAsync(TestContext.Current.CancellationToken);
            var storedVolume = await context.Volumes.SingleAsync(TestContext.Current.CancellationToken);
            var storedOrder = await context.Orders.SingleAsync(TestContext.Current.CancellationToken);
            var storedOrderItem = await context.OrderItems.SingleAsync(TestContext.Current.CancellationToken);

            Assert.Equivalent(coverImage, storedCoverImage, strict: true);
            Assert.Equivalent(series, storedSeries, strict: true);
            Assert.Equivalent(edition, storedEdition, strict: true);
            Assert.Equivalent(volume, storedVolume, strict: true);
            Assert.Equivalent(order, storedOrder, strict: true);
            Assert.Equivalent(orderItem, storedOrderItem, strict: true);
        }
    }

    /// <summary>
    /// Two volumes cannot have the same ISBN, even if they belong to different editions
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DuplicateIsbnIsRejected()
    {
        var series = CreateSeries();
        var firstEdition = CreateEdition(series);
        var secondEdition = CreateEdition(series);

        await AddAsync(series, firstEdition, secondEdition, CreateVolume(firstEdition, Isbn));

        await AssertUniqueViolationAsync("ix_volumes_isbn", CreateVolume(secondEdition, Isbn));
    }

    /// <summary>
    /// Any number of volumes can have no ISBN
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumesWithoutIsbnDoNotConflict()
    {
        var series = CreateSeries();
        var edition = CreateEdition(series);

        await AddAsync(series, edition, CreateVolume(edition, null), CreateVolume(edition, null));

        await using (var context = CreateContext())
        {
            Assert.Equal(2, await context.Volumes.CountAsync(TestContext.Current.CancellationToken));
        }
    }

    /// <summary>
    /// The ISBN of a deleted volume can be used by another volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task IsbnOfDeletedVolumeCanBeReused()
    {
        var series = CreateSeries();
        var edition = CreateEdition(series);
        var deleted = CreateVolume(edition, Isbn);
        var replacement = CreateVolume(edition, Isbn);

        await AddAsync(series, edition, deleted);
        await DeleteAsync(deleted);
        await AddAsync(replacement);

        await using (var context = CreateContext())
        {
            var stored = await context.Volumes.SingleAsync(TestContext.Current.CancellationToken);

            Assert.Equal(replacement.Id, stored.Id);
            Assert.Equal(Isbn, stored.Isbn);
        }
    }

    /// <summary>
    /// Two series cannot be linked to the same AniList medium
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DuplicateAniListMediaIdIsRejected()
    {
        await AddAsync(CreateSeries());

        await AssertUniqueViolationAsync("ix_series_ani_list_media_id", CreateSeries());
    }

    /// <summary>
    /// A deleted series can be added again as a new one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AniListMediaIdOfDeletedSeriesCanBeReused()
    {
        var deleted = CreateSeries();
        var replacement = CreateSeries();

        await AddAsync(deleted);
        await DeleteAsync(deleted);
        await AddAsync(replacement);

        await using (var context = CreateContext())
        {
            var stored = await context.Series.SingleAsync(TestContext.Current.CancellationToken);

            Assert.Equal(replacement.Id, stored.Id);
            Assert.Equal(AniListMediaId, stored.AniListMediaId);
        }
    }

    /// <summary>
    /// Creates a series linked to <see cref="AniListMediaId"/>
    /// </summary>
    /// <returns>The series</returns>
    private static Series CreateSeries()
    {
        return new Series
               {
                   Id = Guid.CreateVersion7(),
                   AniListMediaId = AniListMediaId,
                   Type = SeriesType.Manga,
                   TitleRomaji = "Series"
               };
    }

    /// <summary>
    /// Creates an edition
    /// </summary>
    /// <param name="series">Series the edition belongs to</param>
    /// <returns>The edition</returns>
    private static Edition CreateEdition(Series series)
    {
        return new Edition
               {
                   Id = Guid.CreateVersion7(),
                   SeriesId = series.Id,
                   Name = "Edition",
                   Language = EditionLanguage.De
               };
    }

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <param name="edition">Edition the volume belongs to</param>
    /// <param name="isbn">ISBN of the volume</param>
    /// <returns>The volume</returns>
    private static Volume CreateVolume(Edition edition, string? isbn)
    {
        return new Volume
               {
                   Id = Guid.CreateVersion7(),
                   EditionId = edition.Id,
                   Number = 1,
                   Isbn = isbn
               };
    }

    /// <summary>
    /// Creates a context connected to the database of the test
    /// </summary>
    /// <returns>The context</returns>
    private TsundokuDbContext CreateContext()
    {
        Assert.NotNull(_options);

        return new TsundokuDbContext(_options);
    }

    /// <summary>
    /// Adds entities in a new context
    /// </summary>
    /// <param name="entities">Entities to add</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddAsync(params EntityBase[] entities)
    {
        await using (var context = CreateContext())
        {
            context.AddRange(entities);

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Soft-deletes an entity in a new context
    /// </summary>
    /// <param name="entity">Entity to delete</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task DeleteAsync(EntityBase entity)
    {
        await using (var context = CreateContext())
        {
            context.Remove(entity);

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Asserts that adding an entity violates a unique index
    /// </summary>
    /// <param name="indexName">Name of the index</param>
    /// <param name="entity">Entity to add</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertUniqueViolationAsync(string indexName, EntityBase entity)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(entity));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);

        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgresException.SqlState);
        Assert.Equal(indexName, postgresException.ConstraintName);
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
        var builder = new DbContextOptionsBuilder<TsundokuDbContext>();

        builder.UseTsundokuDatabase(await _database.CreateDatabaseAsync())
               .AddInterceptors(new VersioningInterceptor(timeProvider, new FixedAuditUserProvider()));

        _options = builder.Options;

        await using (var context = CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    #endregion // IAsyncDisposable
}