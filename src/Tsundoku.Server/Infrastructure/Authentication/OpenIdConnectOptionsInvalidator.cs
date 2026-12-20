using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Clears the cached options of the OpenID Connect handler whenever the settings of the provider change
/// </summary>
/// <remarks>
/// The handler rebuilds its options on the next request, including a new configuration manager, so a changed authority,
/// client ID or client secret takes effect without a restart. Reloads of the configuration that leave these settings unchanged,
/// for example a changed time zone, keep the options and the cached discovery document.
/// </remarks>
public sealed class OpenIdConnectOptionsInvalidator : IHostedService, IDisposable
{
    #region Fields

    /// <summary>
    /// Settings of the OpenID Connect provider
    /// </summary>
    private readonly IOptionsMonitor<OidcOptions> _oidcOptions;

    /// <summary>
    /// Cache of the handler options
    /// </summary>
    private readonly IOptionsMonitorCache<OpenIdConnectOptions> _cache;

    /// <summary>
    /// Settings the cached handler options were built from
    /// </summary>
    private volatile OidcOptions? _appliedSettings;

    /// <summary>
    /// Subscription to changes of the settings
    /// </summary>
    private IDisposable? _subscription;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenIdConnectOptionsInvalidator"/> class
    /// </summary>
    /// <param name="oidcOptions">Settings of the OpenID Connect provider</param>
    /// <param name="cache">Cache of the handler options</param>
    public OpenIdConnectOptionsInvalidator(IOptionsMonitor<OidcOptions> oidcOptions, IOptionsMonitorCache<OpenIdConnectOptions> cache)
    {
        _oidcOptions = oidcOptions;
        _cache = cache;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Clears the cached handler options
    /// </summary>
    public void Invalidate()
    {
        _cache.TryRemove(OpenIdConnectDefaults.AuthenticationScheme);
    }

    /// <summary>
    /// Records the settings the handler options are built from
    /// </summary>
    /// <param name="settings">Settings of the OpenID Connect provider</param>
    public void SetAppliedSettings(OidcOptions settings)
    {
        _appliedSettings = settings;
    }

    /// <summary>
    /// Checks whether two settings configure the handler the same way
    /// </summary>
    /// <param name="first">First settings</param>
    /// <param name="second">Second settings</param>
    /// <returns><see langword="true"/> if the settings used by the handler are equal</returns>
    private static bool AreEquivalent(OidcOptions first, OidcOptions second)
    {
        return string.Equals(first.Authority, second.Authority, StringComparison.Ordinal)
               && string.Equals(first.ClientId, second.ClientId, StringComparison.Ordinal)
               && string.Equals(first.ClientSecret, second.ClientSecret, StringComparison.Ordinal)
               && first.RequireHttpsMetadata == second.RequireHttpsMetadata;
    }

    /// <summary>
    /// Clears the cached handler options if the settings used by the handler have changed
    /// </summary>
    /// <param name="settings">Changed settings of the OpenID Connect provider</param>
    private void OnSettingsChanged(OidcOptions settings)
    {
        var appliedSettings = _appliedSettings;

        if (appliedSettings != null && AreEquivalent(appliedSettings, settings))
        {
            return;
        }

        Invalidate();
    }

    #endregion // Methods

    #region IHostedService

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _subscription = _oidcOptions.OnChange(OnSettingsChanged);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _subscription?.Dispose();
        _subscription = null;

        return Task.CompletedTask;
    }

    #endregion // IHostedService

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscription?.Dispose();
    }

    #endregion // IDisposable
}