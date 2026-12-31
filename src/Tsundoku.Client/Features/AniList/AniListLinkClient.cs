using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Features.AniList;

/// <summary>
/// Manages the AniList link of the signed-in user, which is only available online and not part of the collection
/// </summary>
/// <remarks>
/// A server that cannot be reached or returns an unexpected response is reported by the result, not by an exception.
/// </remarks>
public sealed class AniListLinkClient
{
    #region Constants

    /// <summary>
    /// Path of the link
    /// </summary>
    private const string Path = "api/anilist/link";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Loads the effects of a removed link into the store
    /// </summary>
    private readonly SyncService _syncService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListLinkClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    /// <param name="syncService">Loads the effects of a removed link into the store</param>
    public AniListLinkClient(HttpClient client, SyncService syncService)
    {
        _client = client;
        _syncService = syncService;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Loads the link
    /// </summary>
    /// <returns>The link, or <see langword="null"/> if it could not be loaded</returns>
    public Task<AniListLinkResponse?> GetAsync()
    {
        return SendAsync(HttpMethod.Get, response => response.Content.ReadFromJsonAsync<AniListLinkResponse>());
    }

    /// <summary>
    /// Starts to link an account
    /// </summary>
    /// <returns>The address at AniList to open, or <see langword="null"/> if the link could not be started</returns>
    public async Task<string?> StartAsync()
    {
        var start = await SendAsync(HttpMethod.Post, response => response.Content.ReadFromJsonAsync<AniListLinkStartResponse>());

        return start?.AuthorizationUrl;
    }

    /// <summary>
    /// Removes the link
    /// </summary>
    /// <returns><see langword="true"/> if no account is linked anymore; <see langword="false"/> if the request failed</returns>
    /// <remarks>
    /// The server deletes the reading progress and the avatar with the link, so they are removed from the collection as well. If the changes
    /// cannot be loaded, unlinking still succeeds; the next synchronization catches up.
    /// </remarks>
    public async Task<bool> UnlinkAsync()
    {
        var isUnlinked = await SendAsync(HttpMethod.Delete, _ => Task.FromResult(true));

        if (isUnlinked)
        {
            await _syncService.PullAsync();
        }

        return isUnlinked;
    }

    /// <summary>
    /// Sends a request
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="method">HTTP method</param>
    /// <param name="read">Reads the result of a successful response</param>
    /// <returns>The result, or the default value if the request failed</returns>
    private async Task<TResult?> SendAsync<TResult>(HttpMethod method, Func<HttpResponseMessage, Task<TResult?>> read)
    {
        try
        {
            using (var request = new HttpRequestMessage(method, Path))
            {
                using (var response = await _client.SendAsync(request))
                {
                    return response.IsSuccessStatusCode
                               ? await read(response)
                               : default;
                }
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException)
        {
            // The timeout of the client cancels the request.
            return default;
        }
    }

    #endregion // Methods
}