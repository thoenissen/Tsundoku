using System.Net;

using Tsundoku.Client.Features.Sync;

namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Synchronizes the reading progress of the signed-in user with AniList, which is only available online
/// </summary>
public sealed class ReadingProgressClient
{
    #region Constants

    /// <summary>
    /// Path of the manual synchronization
    /// </summary>
    private const string Path = "api/anilist/sync";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Loads the new progress into the store
    /// </summary>
    private readonly SyncService _syncService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    /// <param name="syncService">Loads the new progress into the store</param>
    public ReadingProgressClient(HttpClient client, SyncService syncService)
    {
        _client = client;
        _syncService = syncService;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Synchronizes the progress and loads it into the store, also if the user has left the page in the meantime
    /// </summary>
    /// <returns>The result; a server that cannot be reached is reported by it, not by an exception</returns>
    /// <remarks>
    /// The server answers after at most 90 seconds, which is less than the default timeout of <see cref="HttpClient"/>.
    /// </remarks>
    public async Task<ProgressSyncResult> SyncAsync()
    {
        var result = await SendAsync();

        return result.Status == ProgressSyncStatus.Synchronized && await _syncService.PullAsync() == false
                   ? CreateResult(ProgressSyncStatus.NotLoaded)
                   : result;
    }

    /// <summary>
    /// Creates a result
    /// </summary>
    /// <param name="status">Outcome of the synchronization</param>
    /// <param name="retryAfter">Time after which the synchronization can be repeated</param>
    /// <returns>The result</returns>
    private static ProgressSyncResult CreateResult(ProgressSyncStatus status, TimeSpan? retryAfter = null)
    {
        return new ProgressSyncResult
               {
                   Status = status,
                   RetryAfter = retryAfter
               };
    }

    /// <summary>
    /// Interprets the response of the server
    /// </summary>
    /// <param name="response">Response</param>
    /// <returns>The result</returns>
    /// <remarks>
    /// The endpoint always sends a waiting time with the status codes 429 and 503. Without one, they come from another source, such as a proxy.
    /// </remarks>
    private static ProgressSyncResult Interpret(HttpResponseMessage response)
    {
        return (response.StatusCode, response.Headers.RetryAfter?.Delta) switch
               {
                   (HttpStatusCode.NoContent, _) => CreateResult(ProgressSyncStatus.Synchronized),
                   (HttpStatusCode.Conflict, _) => CreateResult(ProgressSyncStatus.NotLinked),
                   (HttpStatusCode.TooManyRequests, { } retryAfter) => CreateResult(ProgressSyncStatus.TooRecent, retryAfter),
                   (HttpStatusCode.ServiceUnavailable, { } retryAfter) => CreateResult(ProgressSyncStatus.RateLimited, retryAfter),
                   (HttpStatusCode.BadGateway, _) => CreateResult(ProgressSyncStatus.AniListFailed),
                   _ => CreateResult(ProgressSyncStatus.Failed)
               };
    }

    /// <summary>
    /// Requests the synchronization
    /// </summary>
    /// <returns>The result</returns>
    private async Task<ProgressSyncResult> SendAsync()
    {
        try
        {
            using (var response = await _client.PostAsync(Path, null))
            {
                return Interpret(response);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            // The timeout of the client cancels the request.
            return CreateResult(ProgressSyncStatus.Failed);
        }
    }

    #endregion // Methods
}