namespace Tsundoku.Server.Features.Setup;

/// <summary>
/// Extension methods to register and activate the first-run setup
/// </summary>
public static class SetupExtensions
{
    #region Constants

    /// <summary>
    /// Timeout of fetching the discovery document
    /// </summary>
    public const int DiscoveryTimeoutSeconds = 10;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Registers the services of the first-run setup
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuSetup(this IServiceCollection services)
    {
        services.AddSingleton<SetupService>();
        services.AddHttpClient<OidcDiscoveryValidator>(client => client.Timeout = TimeSpan.FromSeconds(DiscoveryTimeoutSeconds));

        return services;
    }

    /// <summary>
    /// Generates the setup token if the application is in setup mode
    /// </summary>
    /// <param name="host">Host of the application</param>
    /// <remarks>
    /// The setup mode depends on the stored settings, so this has to run after <see cref="Infrastructure.Settings.SystemSettingsHostExtensions.LoadSystemSettingsAsync"/>.
    /// </remarks>
    public static void InitializeSetup(this IHost host)
    {
        host.Services
            .GetRequiredService<SetupService>()
            .Initialize();
    }

    /// <summary>
    /// Redirects every request to the setup wizard while the application is in setup mode
    /// </summary>
    /// <param name="app">Builder of the request pipeline</param>
    /// <returns>The builder</returns>
    public static IApplicationBuilder UseTsundokuSetupMode(this IApplicationBuilder app)
    {
        return app.UseMiddleware<SetupModeMiddleware>();
    }

    #endregion // Methods
}