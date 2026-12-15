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
    public static async Task MigrateDatabaseAsync(this IHost host)
    {
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

            await context.Database.MigrateAsync();
        }
    }

    #endregion // Methods
}