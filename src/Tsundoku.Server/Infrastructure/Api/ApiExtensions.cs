using Tsundoku.Server.Features.Account;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Features.Metadata;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Settings;
using Tsundoku.Server.Features.Setup;
using Tsundoku.Server.Features.Sync;

namespace Tsundoku.Server.Infrastructure.Api;

/// <summary>
/// Extension methods to protect and map the server API
/// </summary>
public static class ApiExtensions
{
    #region Methods

    /// <summary>
    /// Rejects API requests without the anti-CSRF header, except those reading a cover image and the return from AniList
    /// </summary>
    /// <param name="app">Builder of the request pipeline</param>
    /// <returns>The builder</returns>
    public static IApplicationBuilder UseTsundokuAntiCsrf(this IApplicationBuilder app)
    {
        return app.UseMiddleware<AntiCsrfMiddleware>();
    }

    /// <summary>
    /// Maps all API endpoints below <see cref="ApiPaths.Prefix"/>
    /// </summary>
    /// <param name="endpoints">Endpoint route builder</param>
    /// <returns>The route group of the API</returns>
    /// <remarks>
    /// Every API endpoint requires an authenticated user unless it explicitly allows anonymous access.
    /// Unknown API paths are answered with 404 instead of the client host page, regardless of the authentication.
    /// </remarks>
    public static RouteGroupBuilder MapTsundokuApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup(ApiPaths.Prefix)
                           .RequireAuthorization();

        api.MapSetupEndpoints();
        api.MapAccountApiEndpoints();
        api.MapAniListEndpoints();
        api.MapAniListLinkEndpoints();
        api.MapMetadataEndpoints();
        api.MapReadingProgressEndpoints();
        api.MapCoverEndpoints();
        api.MapSyncEndpoints();
        api.MapSystemSettingsEndpoints();

        api.Map("{**path}", () => Results.NotFound())
           .AllowAnonymous();

        return api;
    }

    #endregion // Methods
}