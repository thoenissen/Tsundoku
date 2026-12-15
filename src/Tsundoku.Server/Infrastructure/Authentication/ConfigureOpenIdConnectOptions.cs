using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Configures the OpenID Connect handler from the system settings
/// </summary>
/// <remarks>
/// The options are built from the current <see cref="OidcOptions"/> every time the options cache of the handler is cleared,
/// see <see cref="OpenIdConnectOptionsInvalidator"/>.
/// </remarks>
public sealed class ConfigureOpenIdConnectOptions : IConfigureNamedOptions<OpenIdConnectOptions>
{
    #region Fields

    /// <summary>
    /// Settings of the OpenID Connect provider
    /// </summary>
    private readonly IOptionsMonitor<OidcOptions> _oidcOptions;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigureOpenIdConnectOptions"/> class
    /// </summary>
    /// <param name="oidcOptions">Settings of the OpenID Connect provider</param>
    public ConfigureOpenIdConnectOptions(IOptionsMonitor<OidcOptions> oidcOptions)
    {
        _oidcOptions = oidcOptions;
    }

    #endregion // Constructor

    #region IConfigureNamedOptions

    /// <inheritdoc/>
    public void Configure(string? name, OpenIdConnectOptions options)
    {
        if (name != OpenIdConnectDefaults.AuthenticationScheme)
        {
            return;
        }

        var settings = _oidcOptions.CurrentValue;

        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.UsePkce = true;
        options.SaveTokens = true;
        options.MapInboundClaims = false;
        options.GetClaimsFromUserInfoEndpoint = false;
        options.DisableTelemetry = true;
        options.TokenValidationParameters.NameClaimType = TsundokuClaimTypes.Name;
        options.EventsType = typeof(TsundokuOpenIdConnectEvents);

        options.Scope.Clear();
        options.Scope.Add(OpenIdConnectScope.OpenId);
        options.Scope.Add(OpenIdConnectScope.OpenIdProfile);

        if (settings.IsConfigured())
        {
            options.Authority = settings.Authority;
            options.ClientId = settings.ClientId;
            options.ClientSecret = settings.ClientSecret;
            options.RequireHttpsMetadata = settings.RequireHttpsMetadata;
        }
        else
        {
            // The handler is initialized on every request to check for its callback paths, which fails without a provider.
            // An empty static configuration keeps it inactive until the setup is complete. Sign-in is not reachable in setup mode.
            options.ClientId = OpenIdConnectDefaults.AuthenticationScheme;
            options.Configuration = new OpenIdConnectConfiguration();
        }
    }

    #endregion // IConfigureNamedOptions

    #region IConfigureOptions

    /// <inheritdoc/>
    public void Configure(OpenIdConnectOptions options)
    {
        Configure(Options.DefaultName, options);
    }

    #endregion // IConfigureOptions
}