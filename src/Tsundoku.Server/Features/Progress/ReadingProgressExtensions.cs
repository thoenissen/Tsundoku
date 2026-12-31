using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Extension methods to register the synchronization of the reading progress
/// </summary>
public static class ReadingProgressExtensions
{
    #region Methods

    /// <summary>
    /// Registers the hourly and the manual synchronization of the reading progress
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuReadingProgress(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ReadingProgressSyncThrottle>();
        services.AddSingleton<ReadingProgressSyncGate>();
        services.AddScoped<ReadingProgressSyncService>();
        services.AddHostedService<ReadingProgressBackgroundService>();

        return services;
    }

    #endregion // Methods
}