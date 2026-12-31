namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Knows which settings are fixed by the server configuration, for example by an environment variable
/// </summary>
/// <remarks>
/// The stored settings have the lowest priority, so a value of any other configuration source always takes precedence, even if it is empty.
/// </remarks>
public sealed class SystemSettingOverrides
{
    #region Fields

    /// <summary>
    /// Configuration of the application
    /// </summary>
    private readonly IConfigurationRoot _configuration;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemSettingOverrides"/> class
    /// </summary>
    /// <param name="configuration">Configuration of the application, which has to be its root</param>
    public SystemSettingOverrides(IConfiguration configuration)
    {
        _configuration = (IConfigurationRoot)configuration;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Checks whether a stored setting would have no effect
    /// </summary>
    /// <param name="key">Configuration key of the setting (see <see cref="SystemSettingKeys"/>)</param>
    /// <returns><see langword="true"/> if a configuration source other than the stored settings contains the key</returns>
    public bool IsOverridden(string key)
    {
        return _configuration.Providers.Any(provider => provider is not SystemSettingsConfigurationProvider
                                                        && provider.TryGet(key, out _));
    }

    #endregion // Methods
}