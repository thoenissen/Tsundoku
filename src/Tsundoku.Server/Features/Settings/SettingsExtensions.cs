using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Features.Settings;

/// <summary>
/// Extension methods of <see cref="IServiceCollection"/> to register the services of the system settings page
/// </summary>
public static class SettingsExtensions
{
    #region Methods

    /// <summary>
    /// Registers the services that read and change the system settings
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuSettings(this IServiceCollection services)
    {
        services.AddSingleton<SystemSettingOverrides>();
        services.AddSingleton<SystemSettingsEditor>();

        return services;
    }

    #endregion // Methods
}