namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Extension methods of <see cref="IHostApplicationBuilder"/> to register the system settings
/// </summary>
public static class SystemSettingsHostApplicationBuilderExtensions
{
    #region Methods

    /// <summary>
    /// Registers the system settings stored in the database as configuration source and binds the typed options
    /// </summary>
    /// <param name="builder">Builder of the application</param>
    /// <returns>The builder</returns>
    /// <remarks>
    /// The source is added with the lowest priority, so <c>appsettings.json</c>, environment variables and every other configuration source can override stored settings.
    /// </remarks>
    public static IHostApplicationBuilder AddTsundokuSystemSettings(this IHostApplicationBuilder builder)
    {
        var provider = new SystemSettingsConfigurationProvider();

        builder.Configuration.Sources.Insert(0, new SystemSettingsConfigurationSource(provider));

        builder.Services.AddSingleton(provider);
        builder.Services.AddSingleton<SystemSettingsService>();

        builder.Services.AddOptions<OidcOptions>().BindConfiguration(OidcOptions.SectionName);
        builder.Services.AddOptions<GeneralOptions>().BindConfiguration(GeneralOptions.SectionName);
        builder.Services.AddOptions<AniListOptions>().BindConfiguration(AniListOptions.SectionName);
        builder.Services.AddOptions<MetadataOptions>().BindConfiguration(MetadataOptions.SectionName);

        return builder;
    }

    #endregion // Methods
}