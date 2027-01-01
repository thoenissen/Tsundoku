using Tsundoku.Server.Features.Orders;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Scan;
using Tsundoku.Server.Features.Series;
using Tsundoku.Server.Features.Volumes;

namespace Tsundoku.Server.Features.Sync;

/// <summary>
/// Extension methods to register the synchronization with the clients
/// </summary>
public static class SyncExtensions
{
    #region Methods

    /// <summary>
    /// Registers the change feed and the execution of commands
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuSync(this IServiceCollection services)
    {
        services.AddScoped<ChangeFeedService>();
        services.AddScoped<SyncCommandExecutor>();
        services.AddScoped<SeriesCommandHandler>();
        services.AddScoped<EditionCommandHandler>();
        services.AddScoped<VolumeCommandHandler>();
        services.AddScoped<OrderCommandHandler>();
        services.AddScoped<OrderItemUpdater>();
        services.AddScoped<VolumeReadOverrideCommandHandler>();
        services.AddScoped<VolumeReadOverrideUpdater>();
        services.AddScoped<UnresolvedScanCommandHandler>();

        return services;
    }

    #endregion // Methods
}