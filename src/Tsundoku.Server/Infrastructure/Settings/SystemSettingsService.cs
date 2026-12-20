using System.Security.Cryptography;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;

namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Writes the system settings to the database and loads them into the configuration
/// </summary>
/// <remarks>
/// <para>
/// Secret values are encrypted with ASP.NET Core Data Protection before they are stored and decrypted when they are loaded.
/// The keys in <see cref="SystemSettingKeys.Secrets"/> are always treated as secrets. Known keys are stored in their canonical casing.
/// </para>
/// <para>
/// Writes and loads are serialized, so the configuration always reflects the latest stored state. The change listeners of the
/// configuration are notified after the lock has been released, and an older state never replaces a newer one.
/// </para>
/// </remarks>
public sealed class SystemSettingsService : IDisposable
{
    #region Constants

    /// <summary>
    /// Data Protection purpose of the secret values
    /// </summary>
    public const string ProtectorPurpose = "Tsundoku.SystemSettings";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Creates the scopes providing the database context
    /// </summary>
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>
    /// Provider exposing the settings as configuration values
    /// </summary>
    private readonly SystemSettingsConfigurationProvider _provider;

    /// <summary>
    /// Encrypts and decrypts secret values
    /// </summary>
    private readonly IDataProtector _protector;

    /// <summary>
    /// Logger of the service
    /// </summary>
    private readonly ILogger<SystemSettingsService> _logger;

    /// <summary>
    /// Serializes writes and loads
    /// </summary>
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>
    /// Serializes the replacement of the values held by the provider
    /// </summary>
    private readonly Lock _publishLock = new();

    /// <summary>
    /// Number of the latest state loaded from the database, guarded by <see cref="_lock"/>
    /// </summary>
    private long _loadedVersion;

    /// <summary>
    /// Number of the state held by the provider, guarded by <see cref="_publishLock"/>
    /// </summary>
    private long _publishedVersion;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemSettingsService"/> class
    /// </summary>
    /// <param name="scopeFactory">Creates the scopes providing the database context</param>
    /// <param name="provider">Provider exposing the settings as configuration values</param>
    /// <param name="dataProtectionProvider">Provides the protector of the secret values</param>
    /// <param name="logger">Logger of the service</param>
    public SystemSettingsService(IServiceScopeFactory scopeFactory,
                                 SystemSettingsConfigurationProvider provider,
                                 IDataProtectionProvider dataProtectionProvider,
                                 ILogger<SystemSettingsService> logger)
    {
        _scopeFactory = scopeFactory;
        _provider = provider;
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Stores a single setting and reloads the configuration
    /// </summary>
    /// <param name="key">Configuration key of the setting (see <see cref="SystemSettingKeys"/>)</param>
    /// <param name="value">New plain text value, or <see langword="null"/> to remove the setting</param>
    /// <param name="isSecret">Whether the value is a secret and has to be stored encrypted; ignored for the keys in <see cref="SystemSettingKeys.Secrets"/>, which are always encrypted</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task SetAsync(string key, string? value, bool isSecret, CancellationToken cancellationToken = default)
    {
        var change = new SystemSettingChange
                     {
                         Key = key,
                         Value = value,
                         IsSecret = isSecret
                     };

        return SetAsync([change], cancellationToken);
    }

    /// <summary>
    /// Stores several settings at once and reloads the configuration a single time
    /// </summary>
    /// <param name="changes">Changes to apply; if a key occurs more than once (compared case-insensitively), the last change wins</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Once the changes are stored, the configuration is reloaded even if <paramref name="cancellationToken"/> is cancelled,
    /// so the configuration never falls behind the database.
    /// </remarks>
    public async Task SetAsync(IEnumerable<SystemSettingChange> changes, CancellationToken cancellationToken = default)
    {
        var changesByKey = NormalizeChanges(changes);

        List<KeyValuePair<string, string>> values;
        long version;

        await _lock.WaitAsync(cancellationToken);

        try
        {
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();
                var settings = await context.SystemSettings
                                            .ToDictionaryAsync(setting => setting.Key, StringComparer.OrdinalIgnoreCase, cancellationToken);

                foreach (var change in changesByKey.Values)
                {
                    ApplyChange(context, settings.GetValueOrDefault(change.Key), change);
                }

                await context.SaveChangesAsync(cancellationToken);

                values = await LoadAsync(context, CancellationToken.None);
                version = ++_loadedVersion;
            }
        }
        finally
        {
            _lock.Release();
        }

        Publish(version, values);
    }

    /// <summary>
    /// Loads all settings from the database into the configuration
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        List<KeyValuePair<string, string>> values;
        long version;

        await _lock.WaitAsync(cancellationToken);

        try
        {
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                values = await LoadAsync(scope.ServiceProvider.GetRequiredService<TsundokuDbContext>(), cancellationToken);
                version = ++_loadedVersion;
            }
        }
        finally
        {
            _lock.Release();
        }

        Publish(version, values);
    }

    /// <summary>
    /// Validates the changes, normalizes their keys and determines whether they are secrets
    /// </summary>
    /// <param name="changes">Changes to apply</param>
    /// <returns>The normalized changes by key; if a key occurs more than once, the last change wins</returns>
    private static Dictionary<string, SystemSettingChange> NormalizeChanges(IEnumerable<SystemSettingChange> changes)
    {
        var changesByKey = new Dictionary<string, SystemSettingChange>(StringComparer.OrdinalIgnoreCase);

        foreach (var change in changes)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(change.Key, nameof(changes));

            var key = SystemSettingKeys.Normalize(change.Key);

            changesByKey.Remove(key);
            changesByKey[key] = new SystemSettingChange
                                {
                                    Key = key,
                                    Value = change.Value,
                                    IsSecret = change.IsSecret || SystemSettingKeys.IsSecret(key)
                                };
        }

        return changesByKey;
    }

    /// <summary>
    /// Applies a change to the tracked setting
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="setting">Stored setting with the same key (compared case-insensitively), or <see langword="null"/> if the setting does not exist yet</param>
    /// <param name="change">Normalized change to apply</param>
    private void ApplyChange(TsundokuDbContext context, SystemSetting? setting, SystemSettingChange change)
    {
        if (change.Value == null)
        {
            if (setting != null)
            {
                context.SystemSettings.Remove(setting);
            }

            return;
        }

        var value = change.IsSecret
                        ? _protector.Protect(change.Value)
                        : change.Value;

        if (setting == null)
        {
            context.SystemSettings.Add(new SystemSetting
                                       {
                                           Key = change.Key,
                                           Value = value,
                                           IsSecret = change.IsSecret
                                       });
        }
        else
        {
            setting.Value = value;
            setting.IsSecret = change.IsSecret;
        }
    }

    /// <summary>
    /// Loads all settings from the database
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>Configuration keys and plain text values of the settings</returns>
    private async Task<List<KeyValuePair<string, string>>> LoadAsync(TsundokuDbContext context, CancellationToken cancellationToken)
    {
        var settings = await context.SystemSettings
                                    .AsNoTracking()
                                    .OrderBy(setting => setting.Key)
                                    .ToListAsync(cancellationToken);

        var values = new List<KeyValuePair<string, string>>(settings.Count);

        foreach (var setting in settings)
        {
            if (TryGetPlainValue(setting, out var value))
            {
                values.Add(new KeyValuePair<string, string>(setting.Key, value));
            }
        }

        return values;
    }

    /// <summary>
    /// Hands loaded settings to the provider and notifies the change listeners of the configuration
    /// </summary>
    /// <param name="version">Number of the loaded state</param>
    /// <param name="values">Configuration keys and plain text values of the settings</param>
    /// <remarks>
    /// The listeners run outside of every lock. A state that is older than the state already held by the provider is discarded,
    /// so the listeners always read the latest values.
    /// </remarks>
    private void Publish(long version, List<KeyValuePair<string, string>> values)
    {
        lock (_publishLock)
        {
            if (version < _publishedVersion)
            {
                return;
            }

            _publishedVersion = version;
            _provider.Replace(values);
        }

        _provider.NotifyReload();
    }

    /// <summary>
    /// Gets the plain text value of a stored setting
    /// </summary>
    /// <param name="setting">Stored setting</param>
    /// <param name="value">Plain text value</param>
    /// <returns><see langword="true"/> if the value is available; <see langword="false"/> if a secret value cannot be decrypted</returns>
    private bool TryGetPlainValue(SystemSetting setting, out string value)
    {
        if (setting.IsSecret == false)
        {
            value = setting.Value;

            return true;
        }

        try
        {
            value = _protector.Unprotect(setting.Value);

            return true;
        }
        catch (CryptographicException exception)
        {
            _logger.LogWarning(exception, "The secret system setting {Key} cannot be decrypted and is ignored.", setting.Key);

            value = string.Empty;

            return false;
        }
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _lock.Dispose();
    }

    #endregion // IDisposable
}