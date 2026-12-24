using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;

namespace Tsundoku.Server.Tests.Infrastructure.Database;

/// <summary>
/// Tests that the server migrates the database on startup
/// </summary>
[Trait("Category", "Integration")]
public sealed class DatabaseMigrationTests : IClassFixture<PostgreSqlFixture>
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseMigrationTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public DatabaseMigrationTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Starting the server applies all migrations to an empty database
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StartupMigratesEmptyDatabase()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

                var appliedMigrations = await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
                var pendingMigrations = await context.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken);

                Assert.Equal(context.Database.GetMigrations(), appliedMigrations);
                Assert.Empty(pendingMigrations);
            }
        }
    }

    /// <summary>
    /// The migrations create every table and index of the model, including those of the collection
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MigrationsCreateEveryTableAndIndex()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

                var created = await context.Database
                                           .SqlQueryRaw<string>("""
                                                                SELECT tablename || ':' || indexname AS "Value"
                                                                FROM pg_indexes
                                                                WHERE schemaname = 'public'
                                                                """)
                                           .ToListAsync(TestContext.Current.CancellationToken);

                var modeled = context.Model
                                     .GetEntityTypes()
                                     .SelectMany(entityType => entityType.GetIndexes()
                                                                         .Select(index => index.GetDatabaseName())
                                                                         .Append(entityType.FindPrimaryKey()?.GetName())
                                                                         .Select(name => $"{entityType.GetTableName()}:{name}"))
                                     .ToList();

                Assert.NotEmpty(modeled);
                Assert.All(modeled, name => Assert.Contains(name, created));

                string[] collection = [
                                          "command_logs:pk_command_logs",
                                          "cover_images:pk_cover_images",
                                          "cover_images:ix_cover_images_change_sequence",
                                          "series:pk_series",
                                          "series:ix_series_ani_list_media_id",
                                          "series:ix_series_change_sequence",
                                          "series:ix_series_cover_image_id",
                                          "editions:pk_editions",
                                          "editions:ix_editions_change_sequence",
                                          "editions:ix_editions_series_id",
                                          "volumes:pk_volumes",
                                          "volumes:ix_volumes_change_sequence",
                                          "volumes:ix_volumes_cover_image_id",
                                          "volumes:ix_volumes_edition_id",
                                          "volumes:ix_volumes_isbn",
                                          "orders:pk_orders",
                                          "orders:ix_orders_change_sequence",
                                          "order_items:pk_order_items",
                                          "order_items:ix_order_items_change_sequence",
                                          "order_items:ix_order_items_order_id",
                                          "order_items:ix_order_items_volume_id"
                                      ];

                Assert.All(collection, name => Assert.Contains(name, created));
            }
        }
    }

    #endregion // Methods
}