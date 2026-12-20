using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;

namespace Tsundoku.Server.Infrastructure.Database;

/// <summary>
/// Extension methods of <see cref="IHost"/> to migrate the database
/// </summary>
public static class DatabaseMigrationExtensions
{
    #region Methods

    /// <summary>
    /// Applies all pending migrations to the application database
    /// </summary>
    /// <param name="host">Host of the application</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// While the database is not reachable yet, the migration is retried by <see cref="DatabaseStartupRetry"/>.
    /// </remarks>
    public static Task MigrateDatabaseAsync(this IHost host)
    {
        return host.Services
                   .GetRequiredService<DatabaseStartupRetry>()
                   .ExecuteAsync("migration", cancellationToken => MigrateAsync(host.Services, cancellationToken));
    }

    /// <summary>
    /// Applies all pending migrations to the application database
    /// </summary>
    /// <param name="services">Services of the application</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using (var scope = services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

            await context.Database.MigrateAsync(cancellationToken);
        }
    }

    #endregion // Methods
}