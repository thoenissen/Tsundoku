namespace Tsundoku.Server.Infrastructure.Api;

/// <summary>
/// Paths of the server API
/// </summary>
public static class ApiPaths
{
    #region Constants

    /// <summary>
    /// Prefix of every API endpoint
    /// </summary>
    public const string Prefix = "/api";

    /// <summary>
    /// Path of the stored cover images
    /// </summary>
    public const string Covers = Prefix + "/covers";

    /// <summary>
    /// Path of the covers of AniList search results
    /// </summary>
    public const string AniListCovers = Prefix + "/anilist/covers";

    /// <summary>
    /// Path of the covers the metadata lookup finds
    /// </summary>
    public const string MetadataCovers = Prefix + "/metadata/covers";

    /// <summary>
    /// Path to which AniList redirects after a user has granted access; it is registered at AniList and therefore must not change
    /// </summary>
    public const string AniListCallback = Prefix + "/anilist/callback";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Checks whether a request targets the API
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns><see langword="true"/> if the request path starts with <see cref="Prefix"/></returns>
    public static bool IsApiRequest(HttpRequest request)
    {
        return request.Path.StartsWithSegments(Prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks whether a request reads a cover image, which browsers do through an <c>img</c> element
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns><see langword="true"/> if it is a <c>GET</c> request below <see cref="Covers"/>, <see cref="AniListCovers"/> or <see cref="MetadataCovers"/></returns>
    public static bool IsCoverImageRequest(HttpRequest request)
    {
        return HttpMethods.IsGet(request.Method)
               && (IsBelow(request.Path, Covers)
                   || IsBelow(request.Path, AniListCovers)
                   || IsBelow(request.Path, MetadataCovers));
    }

    /// <summary>
    /// Checks whether a request is the return of a browser from AniList
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns><see langword="true"/> if it is a <c>GET</c> request for <see cref="AniListCallback"/></returns>
    public static bool IsAniListCallbackRequest(HttpRequest request)
    {
        return HttpMethods.IsGet(request.Method)
               && request.Path.Equals(AniListCallback, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks whether a path is below another one
    /// </summary>
    /// <param name="path">Path</param>
    /// <param name="parent">Parent path</param>
    /// <returns><see langword="true"/> if the path has further segments after the parent path</returns>
    private static bool IsBelow(PathString path, string parent)
    {
        return path.StartsWithSegments(parent, StringComparison.OrdinalIgnoreCase, out var remaining)
               && remaining.Value?.Length > 1;
    }

    #endregion // Methods
}