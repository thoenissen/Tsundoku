using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Features.AniList;

/// <summary>
/// Searches AniList through the server and stores the covers of search results and of media that are already linked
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

    /// <summary>
    /// Path of the media
    /// </summary>
    private const string MediaPath = "api/anilist/media";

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
    /// Stores a cover from AniList on the server, so that a command can refer to it
    /// </summary>
    /// <param name="coverImageUrl">Path of the cover returned by the search or by the lookup of a medium</param>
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
    /// Stores the cover AniList currently has for a medium on the server, so that a command can refer to it
    /// </summary>
    /// <param name="mediaId">Identifier of the medium on AniList</param>
    /// <param name="id">Identifier (UUID v7) of the stored cover</param>
    /// <returns>The outcome; <see cref="CoverStoreStatus.Unavailable"/> also if AniList does not know the medium or has no cover for it</returns>
    public async Task<CoverStoreStatus> StoreCoverOfMediaAsync(int mediaId, Guid id)
    {
        string? coverImageUrl;

        try
        {
            using (var response = await _client.GetAsync($"{MediaPath}/{mediaId}"))
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return CoverStoreStatus.Unavailable;
                }

                if (response.IsSuccessStatusCode == false
                    || await response.Content.ReadFromJsonAsync<AniListMediaResponse>() is not { } media)
                {
                    return CoverStoreStatus.Failed;
                }

                coverImageUrl = media.CoverImageUrl;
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
        catch (JsonException)
        {
            return CoverStoreStatus.Failed;
        }
        catch (NotSupportedException)
        {
            return CoverStoreStatus.Failed;
        }

        return coverImageUrl == null
                   ? CoverStoreStatus.Unavailable
                   : await StoreCoverAsync(coverImageUrl, id);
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