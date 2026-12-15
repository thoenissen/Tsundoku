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

    #endregion // Methods
}