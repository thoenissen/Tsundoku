using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Clears the cached options of the OpenID Connect handler whenever the settings of the provider change
/// </summary>
/// <remarks>
/// The handler rebuilds its options on the next request, including a new configuration manager, so a changed authority,
/// client ID or client secret takes effect without a restart.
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

    #endregion // Methods

    #region IHostedService

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _subscription = _oidcOptions.OnChange(_ => Invalidate());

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