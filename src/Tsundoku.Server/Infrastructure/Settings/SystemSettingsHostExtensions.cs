using Tsundoku.Server.Infrastructure.Database;

namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Extension methods of <see cref="IHost"/> to load the system settings
/// </summary>
public static class SystemSettingsHostExtensions
{
    #region Methods

    /// <summary>
    /// Loads all system settings from the database into the configuration
    /// </summary>
    /// <param name="host">Host of the application</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The settings table only exists after the migrations have been applied, so this has to run after <see cref="DatabaseMigrationExtensions.MigrateDatabaseAsync"/>.
    /// While the database is not reachable, loading is retried by <see cref="DatabaseStartupRetry"/>.
    /// </remarks>
    public static Task LoadSystemSettingsAsync(this IHost host)
    {
        var service = host.Services.GetRequiredService<SystemSettingsService>();

        return host.Services
                   .GetRequiredService<DatabaseStartupRetry>()
                   .ExecuteAsync("system settings", service.ReloadAsync);
    }

    #endregion // Methods
}