using System.Globalization;

using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// API endpoints for AniList
/// </summary>
public static class AniListEndpoints
{
    #region Constants

    /// <summary>
    /// Value of the header <c>Cache-Control</c> of a cover
    /// </summary>
    /// <remarks>
    /// Browsers may keep a cover for 30 days, but not forever, because AniList can replace the image behind some file names.
    /// Shared caches must not keep it, because the endpoint requires a signed-in user.
    /// </remarks>
    public const string CoverCacheControl = "private, max-age=2592000";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Maps the AniList endpoints below <c>/api/anilist</c>
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the AniList endpoints</returns>
    public static RouteGroupBuilder MapAniListEndpoints(this RouteGroupBuilder api)
    {
        var aniList = api.MapGroup("/anilist");

        aniList.MapGet("/search", SearchAsync);
        aniList.MapGet("/covers/{size}/{fileName}", GetCoverAsync);

        return aniList;
    }

    /// <summary>
    /// Searches AniList for manga, light novels and one-shots
    /// </summary>
    /// <param name="query">Search text</param>
    /// <param name="client">AniList client</param>
    /// <param name="response">Current response</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The matches; 400 without a search text, 503 with <c>Retry-After</c> if AniList limits the rate, or 502 for any other failure of AniList</returns>
    private static async Task<IResult> SearchAsync(string? query, AniListClient client, HttpResponse response, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Results.BadRequest();
        }

        try
        {
            return Results.Ok(await client.SearchAsync(query.Trim(), cancellationToken));
        }
        catch (AniListException exception) when (exception.RetryAfter != null)
        {
            response.Headers.RetryAfter = Math.Ceiling(exception.RetryAfter.Value.TotalSeconds).ToString(CultureInfo.InvariantCulture);

            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (AniListException)
        {
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>
    /// Gets the cover of a search result, which is downloaded from AniList unless it is still cached
    /// </summary>
    /// <param name="size">Size of the cover</param>
    /// <param name="fileName">File name of the cover</param>
    /// <param name="downloader">Downloader of the images</param>
    /// <param name="response">Current response</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The image; 404 if the path names no cover of AniList, or 502 if AniList does not provide a valid image, both without cache headers</returns>
    private static async Task<IResult> GetCoverAsync(string size, string fileName, CoverImageDownloader downloader, HttpResponse response, CancellationToken cancellationToken)
    {
        var reference = AniListCoverReference.TryCreate(size, fileName);

        if (reference == null)
        {
            return Results.NotFound();
        }

        try
        {
            var image = await downloader.DownloadAsync(reference.SourceUrl, cancellationToken);

            response.Headers.CacheControl = CoverCacheControl;

            CoverEndpoints.RestrictToSameOrigin(response);

            return Results.Bytes(image.Data, image.ContentType);
        }
        catch (CoverImageException)
        {
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    #endregion // Methods
}