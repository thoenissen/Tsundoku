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
        aniList.MapGet("/media/{id:int}", GetMediaAsync);
        aniList.MapGet("/covers/{size}/{fileName}", GetCoverAsync);
        aniList.MapPut("/covers/{size}/{fileName}/{id:guid}", StoreCoverAsync);

        return aniList;
    }

    /// <summary>
    /// Creates the answer to a request AniList did not answer successfully
    /// </summary>
    /// <param name="exception">Failure of AniList</param>
    /// <param name="response">Current response</param>
    /// <returns>503 with <c>Retry-After</c> if AniList limits the rate; otherwise 502</returns>
    internal static IResult CreateFailureResponse(AniListException exception, HttpResponse response)
    {
        if (exception.RetryAfter == null)
        {
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }

        response.Headers.RetryAfter = Math.Ceiling(exception.RetryAfter.Value.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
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
        catch (AniListException exception)
        {
            return CreateFailureResponse(exception, response);
        }
    }

    /// <summary>
    /// Gets a single manga, light novel or one-shot with its current cover
    /// </summary>
    /// <param name="id">Identifier of the medium on AniList</param>
    /// <param name="client">AniList client</param>
    /// <param name="response">Current response</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The medium; 404 if AniList does not know it, 503 with <c>Retry-After</c> if AniList limits the rate, or 502 for any other failure of AniList</returns>
    private static async Task<IResult> GetMediaAsync(int id, AniListClient client, HttpResponse response, CancellationToken cancellationToken)
    {
        try
        {
            return await client.GetMediaAsync(id, cancellationToken) is { } media
                       ? Results.Ok(media)
                       : Results.NotFound();
        }
        catch (AniListException exception)
        {
            return CreateFailureResponse(exception, response);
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

    /// <summary>
    /// Stores the cover of a medium, which is downloaded from AniList unless it is still cached, so that a command can refer to it
    /// </summary>
    /// <param name="size">Size of the cover</param>
    /// <param name="fileName">File name of the cover</param>
    /// <param name="id">Identifier generated by the client</param>
    /// <param name="service">Service storing the covers</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>
    /// 201 if the image was stored, 204 if the same image is already stored under the identifier, or 409 if the identifier belongs to another or a deleted image;
    /// 400 if the identifier is no UUID v7, 404 if the path names no cover of AniList, or 502 if AniList does not provide a valid image
    /// </returns>
    private static async Task<IResult> StoreCoverAsync(string size, string fileName, Guid id, CoverImageService service, CancellationToken cancellationToken)
    {
        if (CoverEndpoints.IsValidIdentifier(id) == false)
        {
            return Results.BadRequest();
        }

        var reference = AniListCoverReference.TryCreate(size, fileName);

        if (reference == null)
        {
            return Results.NotFound();
        }

        try
        {
            return CoverEndpoints.CreateStoreResponse(id, await service.StoreFromUrlAsync(id, reference.SourceUrl, cancellationToken));
        }
        catch (CoverImageException)
        {
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    #endregion // Methods
}