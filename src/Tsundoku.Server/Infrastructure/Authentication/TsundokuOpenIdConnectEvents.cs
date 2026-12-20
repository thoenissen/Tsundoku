using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using Tsundoku.Server.Features.Account;
using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Events of the OpenID Connect handler
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>The redirect URIs sent to the provider are built from the configured public base URL; without one, the request is used.</item>
/// <item>A validated sign-in creates or updates the <see cref="Data.Entities.AppUser"/> and adds its ID to the principal.</item>
/// <item>Only the ID token is kept in the authentication cookie, which is required to end the provider session on sign-out.</item>
/// <item>The authentication cookie is persistent, so the session survives closing the browser until the cookie expires.</item>
/// </list>
/// </remarks>
public sealed class TsundokuOpenIdConnectEvents : OpenIdConnectEvents
{
    #region Fields

    /// <summary>
    /// Creates and updates the users on sign-in
    /// </summary>
    private readonly UserProvisioningService _provisioningService;

    /// <summary>
    /// General settings providing the public base URL
    /// </summary>
    private readonly IOptionsMonitor<GeneralOptions> _generalOptions;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="TsundokuOpenIdConnectEvents"/> class
    /// </summary>
    /// <param name="provisioningService">Creates and updates the users on sign-in</param>
    /// <param name="generalOptions">General settings providing the public base URL</param>
    public TsundokuOpenIdConnectEvents(UserProvisioningService provisioningService, IOptionsMonitor<GeneralOptions> generalOptions)
    {
        _provisioningService = provisioningService;
        _generalOptions = generalOptions;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the origin of the configured public base URL
    /// </summary>
    /// <param name="origin">Scheme, host and port of the public base URL</param>
    /// <returns><see langword="true"/> if a valid public base URL is configured</returns>
    private bool TryGetPublicOrigin(out string origin)
    {
        origin = string.Empty;

        if (Uri.TryCreate(_generalOptions.CurrentValue.PublicBaseUrl, UriKind.Absolute, out var uri) == false
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        origin = uri.GetLeftPart(UriPartial.Authority);

        return true;
    }

    #endregion // Methods

    #region OpenIdConnectEvents

    /// <inheritdoc/>
    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        if (TryGetPublicOrigin(out var origin))
        {
            // The handler stores this URI in the state and sends it again when redeeming the code.
            context.ProtocolMessage.RedirectUri = origin + context.Options.CallbackPath;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override Task RedirectToIdentityProviderForSignOut(RedirectContext context)
    {
        if (TryGetPublicOrigin(out var origin))
        {
            context.ProtocolMessage.PostLogoutRedirectUri = origin + context.Options.SignedOutCallbackPath;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override async Task TokenValidated(TokenValidatedContext context)
    {
        if (context.Principal?.Identity is not ClaimsIdentity identity)
        {
            context.Fail("The token does not contain an identity.");

            return;
        }

        var culture = RequestCultureResolver.Resolve(context.Request);
        var user = await _provisioningService.ProvisionAsync(context.Principal, culture, context.HttpContext.RequestAborted);

        identity.AddClaim(new Claim(TsundokuClaimTypes.UserId, user.Id.ToString()));
    }

    #endregion // OpenIdConnectEvents

    #region RemoteAuthenticationEvents

    /// <inheritdoc/>
    public override Task TicketReceived(TicketReceivedContext context)
    {
        var properties = context.Properties;

        if (properties != null)
        {
            var idToken = properties.GetTokenValue(OpenIdConnectParameterNames.IdToken);

            properties.StoreTokens(idToken == null
                                       ? []
                                       : [
                                             new AuthenticationToken
                                             {
                                                 Name = OpenIdConnectParameterNames.IdToken,
                                                 Value = idToken
                                             }
                                         ]);

            properties.IsPersistent = true;
        }

        return Task.CompletedTask;
    }

    #endregion // RemoteAuthenticationEvents
}