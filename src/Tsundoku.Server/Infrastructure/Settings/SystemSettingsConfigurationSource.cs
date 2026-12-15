namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Configuration source of the system settings stored in the database
/// </summary>
/// <remarks>
/// The configuration may build its sources more than once, so the source always returns the same provider instance.
/// This keeps the loaded values and allows <see cref="SystemSettingsService"/> to update them.
/// </remarks>
public sealed class SystemSettingsConfigurationSource : IConfigurationSource
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemSettingsConfigurationSource"/> class
    /// </summary>
    /// <param name="provider">Provider holding the system settings</param>
    public SystemSettingsConfigurationSource(SystemSettingsConfigurationProvider provider)
    {
        Provider = provider;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Provider holding the system settings
    /// </summary>
    public SystemSettingsConfigurationProvider Provider { get; }

    #endregion // Properties

    #region IConfigurationSource

    /// <inheritdoc/>
    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return Provider;
    }

    #endregion // IConfigurationSource
}