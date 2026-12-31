using System.Globalization;
using System.Security.Claims;

using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Infrastructure.Authentication;

namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// API endpoint to synchronize the reading progress
/// </summary>
public static class ReadingProgressEndpoints
{
    #region Methods

    /// <summary>
    /// Maps the endpoint <c>/api/anilist/sync</c>
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the endpoint</returns>
    public static RouteGroupBuilder MapReadingProgressEndpoints(this RouteGroupBuilder api)
    {
        var aniList = api.MapGroup("/anilist");

        aniList.MapPost("/sync", SyncAsync);

        return aniList;
    }

    /// <summary>
    /// Synchronizes the reading progress of the signed-in user
    /// </summary>
    /// <param name="principal">Principal of the request</param>
    /// <param name="service">Service synchronizing the reading progress</param>
    /// <param name="response">Current response</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>
    /// 204 if the progress was synchronized; 401 if the user no longer exists, 409 if no account is linked or the link has expired, 429 with <c>Retry-After</c> if the last
    /// synchronization was too recent, 503 with <c>Retry-After</c> if AniList limits the rate, or 502 for any other failure of AniList
    /// </returns>
    private static async Task<IResult> SyncAsync(ClaimsPrincipal principal, ReadingProgressSyncService service, HttpResponse response, CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return Results.Unauthorized();
        }

        try
        {
            var result = await service.SyncManuallyAsync(userId, cancellationToken);

            if (result.RetryAfter is { } delay)
            {
                response.Headers.RetryAfter = Math.Ceiling(delay.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            }

            return result.Status switch
                   {
                       ReadingProgressSyncStatus.Synchronized => Results.NoContent(),
                       ReadingProgressSyncStatus.UserNotFound => Results.Unauthorized(),
                       ReadingProgressSyncStatus.NotLinked => Results.Conflict(),
                       ReadingProgressSyncStatus.Throttled => Results.StatusCode(StatusCodes.Status429TooManyRequests),
                       _ => throw new InvalidOperationException($"The status '{result.Status}' is not supported.")
                   };
        }
        catch (AniListException exception)
        {
            return AniListEndpoints.CreateFailureResponse(exception, response);
        }
    }

    #endregion // Methods
}