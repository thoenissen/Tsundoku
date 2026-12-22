using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Features.AniList;

/// <summary>
/// Searches AniList through the server and stores the covers of the search results
/// </summary>
/// <remarks>
/// Search results are not part of the collection, so pages may use this class. Storing a cover does not change the collection
/// either: only the command that refers to the cover does.
/// </remarks>
public sealed class AniListSearchClient
{
    #region Constants

    /// <summary>
    /// Path of the search
    /// </summary>
    private const string SearchPath = "api/anilist/search";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListSearchClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    public AniListSearchClient(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Searches for manga, light novels and one-shots
    /// </summary>
    /// <param name="query">Search text</param>
    /// <returns>The result of the search</returns>
    public async Task<AniListSearchResult> SearchAsync(string query)
    {
        try
        {
            using (var response = await _client.GetAsync($"{SearchPath}?query={Uri.EscapeDataString(query)}"))
            {
                if (response.StatusCode == HttpStatusCode.ServiceUnavailable
                    && response.Headers.RetryAfter != null)
                {
                    return CreateResult(AniListSearchStatus.RateLimited);
                }

                if (response.IsSuccessStatusCode == false)
                {
                    return CreateResult(AniListSearchStatus.Failed);
                }

                var media = await response.Content.ReadFromJsonAsync<List<AniListMediaResponse>>();

                return media == null
                           ? CreateResult(AniListSearchStatus.Failed)
                           : new AniListSearchResult
                             {
                                 Status = AniListSearchStatus.Succeeded,
                                 Media = media
                             };
            }
        }
        catch (HttpRequestException)
        {
            return CreateResult(AniListSearchStatus.Failed);
        }
        catch (OperationCanceledException)
        {
            // The timeout of the client cancels the request.
            return CreateResult(AniListSearchStatus.Failed);
        }
        catch (JsonException)
        {
            return CreateResult(AniListSearchStatus.Failed);
        }
        catch (NotSupportedException)
        {
            return CreateResult(AniListSearchStatus.Failed);
        }
    }

    /// <summary>
    /// Stores the cover of a search result on the server, so that a command can refer to it
    /// </summary>
    /// <param name="coverImageUrl">Path of the cover returned by the search</param>
    /// <param name="id">Identifier (UUID v7) of the stored cover; repeating the call with the same identifier stores the cover only once</param>
    /// <returns>The outcome</returns>
    public async Task<CoverStoreStatus> StoreCoverAsync(string coverImageUrl, Guid id)
    {
        try
        {
            using (var response = await _client.PutAsync($"{coverImageUrl}/{id}", null))
            {
                return response.StatusCode switch
                       {
                           HttpStatusCode.Created or HttpStatusCode.NoContent => CoverStoreStatus.Stored,
                           HttpStatusCode.NotFound or HttpStatusCode.Conflict or HttpStatusCode.BadGateway => CoverStoreStatus.Unavailable,
                           _ => CoverStoreStatus.Failed
                       };
            }
        }
        catch (HttpRequestException)
        {
            return CoverStoreStatus.Failed;
        }
        catch (OperationCanceledException)
        {
            // The timeout of the client cancels the request.
            return CoverStoreStatus.Failed;
        }
    }

    /// <summary>
    /// Creates a result without matches
    /// </summary>
    /// <param name="status">Outcome of the search</param>
    /// <returns>The result</returns>
    private static AniListSearchResult CreateResult(AniListSearchStatus status)
    {
        return new AniListSearchResult
               {
                   Status = status
               };
    }

    #endregion // Methods
}