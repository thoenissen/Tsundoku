using Tsundoku.Server.Infrastructure.Api;
using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Redirect URL of the AniList API client
/// </summary>
/// <remarks>
/// AniList only accepts the URL registered for the API client, so the one shown to the administrator and the one sent to AniList must not differ.
/// </remarks>
public static class AniListRedirectUrl
{
    #region Methods

    /// <summary>
    /// Creates the redirect URL
    /// </summary>
    /// <param name="options">General settings with the public base URL</param>
    /// <param name="request">Current request, which provides the origin if no public base URL is configured</param>
    /// <returns>The absolute URL</returns>
    public static string Create(GeneralOptions options, HttpRequest request)
    {
        if (options.TryGetPublicOrigin(out var origin) == false)
        {
            origin = $"{request.Scheme}://{request.Host}{request.PathBase}";
        }

        return origin + ApiPaths.AniListCallback;
    }

    #endregion // Methods
}