using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using Tsundoku.Server.Features.Account;
using Tsundoku.Server.Infrastructure.Api;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Events of the OpenID Connect handler
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Unauthenticated API requests are answered with 401 instead of a redirect to the provider.</item>
/// <item>A validated sign-in creates or updates the <see cref="Data.Entities.AppUser"/> and adds its ID to the principal.</item>
/// <item>Only the ID token is kept in the authentication cookie, which is required to end the provider session on sign-out.</item>
/// </list>
/// </remarks>
public sealed class TsundokuOpenIdConnectEvents : OpenIdConnectEvents
{
    #region Fields

    /// <summary>
    /// Creates and updates the users on sign-in
    /// </summary>
    private readonly UserProvisioningService _provisioningService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="TsundokuOpenIdConnectEvents"/> class
    /// </summary>
    /// <param name="provisioningService">Creates and updates the users on sign-in</param>
    public TsundokuOpenIdConnectEvents(UserProvisioningService provisioningService)
    {
        _provisioningService = provisioningService;
    }

    #endregion // Constructor

    #region OpenIdConnectEvents

    /// <inheritdoc/>
    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        if (ApiPaths.IsApiRequest(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.HandleResponse();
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
        }

        return Task.CompletedTask;
    }

    #endregion // RemoteAuthenticationEvents
}