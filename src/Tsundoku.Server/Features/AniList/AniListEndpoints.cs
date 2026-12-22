using System.Globalization;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// API endpoints for AniList
/// </summary>
public static class AniListEndpoints
{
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

    #endregion // Methods
}