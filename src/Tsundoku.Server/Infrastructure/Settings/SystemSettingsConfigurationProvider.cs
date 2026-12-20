namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Provides the system settings stored in the database as configuration values
/// </summary>
/// <remarks>
/// The values are loaded by <see cref="SystemSettingsService"/> once the database is available and after every change.
/// Each update triggers a configuration reload, so <see cref="Microsoft.Extensions.Options.IOptionsMonitor{TOptions}"/> sees the new values without a restart.
/// </remarks>
public sealed class SystemSettingsConfigurationProvider : ConfigurationProvider
{
    #region Methods

    /// <summary>
    /// Replaces all values of the provider and triggers a configuration reload
    /// </summary>
    /// <param name="settings">Configuration keys and plain text values of the system settings</param>
    public void Update(IEnumerable<KeyValuePair<string, string>> settings)
    {
        Replace(settings);
        NotifyReload();
    }

    /// <summary>
    /// Replaces all values of the provider without triggering a configuration reload
    /// </summary>
    /// <param name="settings">Configuration keys and plain text values of the system settings</param>
    /// <remarks>
    /// The values are replaced atomically. Call <see cref="NotifyReload"/> afterwards to inform the change listeners.
    /// </remarks>
    public void Replace(IEnumerable<KeyValuePair<string, string>> settings)
    {
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in settings)
        {
            data[key] = value;
        }

        Data = data;
    }

    /// <summary>
    /// Triggers a configuration reload, so the change listeners read the current values
    /// </summary>
    public void NotifyReload()
    {
        OnReload();
    }

    #endregion // Methods
}