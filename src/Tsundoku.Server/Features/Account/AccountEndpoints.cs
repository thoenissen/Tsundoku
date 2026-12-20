using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace Tsundoku.Server.Features.Account;

/// <summary>
/// Sign-in and sign-out endpoints
/// </summary>
/// <remarks>
/// The endpoints are navigated to by the browser, so they live outside of <c>/api</c> and do not require the anti-CSRF header.
/// </remarks>
public static class AccountEndpoints
{
    #region Constants

    /// <summary>
    /// Path of the sign-in endpoint
    /// </summary>
    public const string LoginPath = "/account/login";

    /// <summary>
    /// Path of the sign-out endpoint
    /// </summary>
    public const string LogoutPath = "/account/logout";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Maps the sign-in and sign-out endpoints
    /// </summary>
    /// <param name="endpoints">Endpoint route builder</param>
    /// <returns>The endpoint route builder</returns>
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(LoginPath, Login)
                 .AllowAnonymous();

        endpoints.MapPost(LogoutPath, Logout)
                 .AllowAnonymous();

        return endpoints;
    }

    /// <summary>
    /// Starts the sign-in at the OpenID Connect provider
    /// </summary>
    /// <param name="returnUrl">Local URL to return to after signing in</param>
    /// <returns>The challenge result</returns>
    /// <remarks>
    /// The OpenID Connect handler is challenged explicitly, because the default challenge of the application answers 401.
    /// </remarks>
    private static IResult Login(string? returnUrl)
    {
        var properties = new AuthenticationProperties
                         {
                             RedirectUri = LocalReturnUrl.Normalize(returnUrl)
                         };

        return Results.Challenge(properties, [OpenIdConnectDefaults.AuthenticationScheme]);
    }

    /// <summary>
    /// Signs out of the application and ends the session at the OpenID Connect provider
    /// </summary>
    /// <param name="context">Context of the request</param>
    /// <returns>The sign-out result, or 400 if the request was not sent by the application itself</returns>
    /// <remarks>
    /// Sign-out is only accepted as POST. The authentication cookie is <c>SameSite=Strict</c>, so a cross-site form cannot sign out a user.
    /// Forms of other hosts of the same site are rejected by <see cref="SameOriginRequest"/>.
    /// </remarks>
    private static IResult Logout(HttpContext context)
    {
        if (SameOriginRequest.IsSameOrigin(context.Request) == false)
        {
            return Results.BadRequest();
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            return Results.LocalRedirect(LocalReturnUrl.Default);
        }

        var properties = new AuthenticationProperties
                         {
                             RedirectUri = LocalReturnUrl.Default
                         };

        return Results.SignOut(properties, [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
    }

    #endregion // Methods
}