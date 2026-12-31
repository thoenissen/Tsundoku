using System.Security.Claims;

using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Authentication;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// API endpoints to link the signed-in user with an AniList account
/// </summary>
public static class AniListLinkEndpoints
{
    #region Constants

    /// <summary>
    /// Name of the cookie with the pending link
    /// </summary>
    /// <remarks>
    /// The prefix lets browsers accept the cookie only from this host, over HTTPS and for the whole host.
    /// </remarks>
    public const string CookieName = "__Host-Tsundoku-AniList";

    /// <summary>
    /// Value of the parameter <c>error</c> if the user has denied the access
    /// </summary>
    private const string AccessDeniedError = "access_denied";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Maps the endpoints of the AniList link below <c>/api/anilist</c>
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the endpoints</returns>
    public static RouteGroupBuilder MapAniListLinkEndpoints(this RouteGroupBuilder api)
    {
        var aniList = api.MapGroup("/anilist");

        aniList.MapGet("/link", GetLinkAsync);
        aniList.MapPost("/link", StartLink);
        aniList.MapDelete("/link", UnlinkAsync);
        aniList.MapGet("/callback", CompleteLinkAsync)
               .AllowAnonymous();

        return aniList;
    }

    /// <summary>
    /// Creates the attributes of the cookie with the pending link
    /// </summary>
    /// <returns>The attributes, which are required to delete the cookie as well</returns>
    /// <remarks>
    /// The return from AniList is a navigation started by another site. Browsers send a <c>Lax</c> cookie with it, but no <c>Strict</c> one.
    /// </remarks>
    private static CookieOptions CreateCookieOptions()
    {
        return new CookieOptions
               {
                   HttpOnly = true,
                   Secure = true,
                   SameSite = SameSiteMode.Lax,
                   Path = "/",
                   MaxAge = AniListLinkStateProtector.Lifetime,
                   IsEssential = true
               };
    }

    /// <summary>
    /// Gets the AniList link of the signed-in user
    /// </summary>
    /// <param name="principal">Principal of the request</param>
    /// <param name="service">Service managing the links</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The link, or 401 if the user no longer exists</returns>
    private static async Task<IResult> GetLinkAsync(ClaimsPrincipal principal, AniListLinkService service, CancellationToken cancellationToken)
    {
        return principal.GetUserId() is { } userId
               && await service.GetAsync(userId, cancellationToken) is { } link
                   ? Results.Ok(link)
                   : Results.Unauthorized();
    }

    /// <summary>
    /// Starts to link the signed-in user with an AniList account
    /// </summary>
    /// <param name="context">Context of the request</param>
    /// <param name="protector">Creates the pending link</param>
    /// <param name="generalOptions">General settings</param>
    /// <param name="aniListOptions">Settings of the AniList API client</param>
    /// <returns>The address at AniList to open and the cookie with the pending link; 409 if no API client is configured</returns>
    private static IResult StartLink(HttpContext context, AniListLinkStateProtector protector, IOptionsMonitor<GeneralOptions> generalOptions, IOptionsMonitor<AniListOptions> aniListOptions)
    {
        if (context.User.GetUserId() is not { } userId)
        {
            return Results.Unauthorized();
        }

        var options = aniListOptions.CurrentValue;

        if (options.IsConfigured == false
            || options.ClientId is not { } clientId)
        {
            return Results.Conflict();
        }

        var link = protector.Create(userId, AniListRedirectUrl.Create(generalOptions.CurrentValue, context.Request));

        context.Response.Cookies.Append(CookieName, protector.Protect(link), CreateCookieOptions());

        return Results.Ok(new AniListLinkStartResponse
                          {
                              AuthorizationUrl = AniListOAuthClient.CreateAuthorizationUrl(clientId, link.RedirectUrl, link.State)
                          });
    }

    /// <summary>
    /// Removes the AniList link of the signed-in user
    /// </summary>
    /// <param name="principal">Principal of the request</param>
    /// <param name="service">Service managing the links</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>204, also if no account was linked, or 401 if the user no longer exists</returns>
    private static async Task<IResult> UnlinkAsync(ClaimsPrincipal principal, AniListLinkService service, CancellationToken cancellationToken)
    {
        return principal.GetUserId() is { } userId
               && await service.UnlinkAsync(userId, cancellationToken)
                   ? Results.NoContent()
                   : Results.Unauthorized();
    }

    /// <summary>
    /// Handles the return from AniList
    /// </summary>
    /// <param name="context">Context of the request</param>
    /// <param name="protector">Checks the pending link</param>
    /// <param name="service">Service managing the links</param>
    /// <param name="code">Authorization code</param>
    /// <param name="state">Value of the pending link</param>
    /// <param name="error">Reason why there is no code</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A redirect to the settings page, which shows the outcome</returns>
    private static async Task<IResult> CompleteLinkAsync(HttpContext context,
                                                         AniListLinkStateProtector protector,
                                                         AniListLinkService service,
                                                         string? code,
                                                         string? state,
                                                         string? error,
                                                         CancellationToken cancellationToken)
    {
        var outcome = await GetOutcomeAsync(context, protector, service, code, state, error, cancellationToken);

        context.Response.Headers.CacheControl = "no-store";

        return Results.LocalRedirect($"~/settings?{AniListLinkQuery.OutcomeParameter}={outcome}");
    }

    /// <summary>
    /// Checks the return from AniList and links the account
    /// </summary>
    /// <param name="context">Context of the request</param>
    /// <param name="protector">Checks the pending link</param>
    /// <param name="service">Service managing the links</param>
    /// <param name="code">Authorization code</param>
    /// <param name="state">Value of the pending link</param>
    /// <param name="error">Reason why there is no code</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    /// <remarks>
    /// The cookie is only deleted by a return that belongs to it, so an old tab does not end a newer attempt.
    /// </remarks>
    private static async Task<AniListLinkOutcome> GetOutcomeAsync(HttpContext context,
                                                                  AniListLinkStateProtector protector,
                                                                  AniListLinkService service,
                                                                  string? code,
                                                                  string? state,
                                                                  string? error,
                                                                  CancellationToken cancellationToken)
    {
        if (error == AccessDeniedError)
        {
            return AniListLinkOutcome.Denied;
        }

        if (protector.Find(context.Request.Cookies[CookieName], state) is not { } link)
        {
            return AniListLinkOutcome.InvalidState;
        }

        context.Response.Cookies.Delete(CookieName, CreateCookieOptions());

        if (string.IsNullOrEmpty(code)
            || string.IsNullOrEmpty(error) == false)
        {
            return AniListLinkOutcome.Failed;
        }

        // The request carries no sign-in, so the change would otherwise be recorded as made by the system.
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TsundokuClaimTypes.UserId, link.UserId.ToString())], CookieName));

        return await service.CompleteAsync(link, code, cancellationToken);
    }

    #endregion // Methods
}