using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Polly.Timeout;

using Tsundoku.Server.Features.AniList.Protocol;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Client of the AniList GraphQL API
/// </summary>
/// <remarks>
/// Every failure is reported as <see cref="AniListException"/> and logged without the search text and the access token.
/// </remarks>
public sealed class AniListClient
{
    #region Constants

    /// <summary>
    /// Number of list entries requested at once, which is the maximum of AniList
    /// </summary>
    public const int ListChunkSize = 500;

    /// <summary>
    /// Message of a response to a request with an invalid access token
    /// </summary>
    private const string InvalidTokenMessage = "Invalid token";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// HTTP client
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// State of the rate limit
    /// </summary>
    private readonly AniListRateLimiter _rateLimiter;

    /// <summary>
    /// Logger of the client
    /// </summary>
    private readonly ILogger<AniListClient> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListClient"/> class
    /// </summary>
    /// <param name="client">HTTP client</param>
    /// <param name="rateLimiter">State of the rate limit</param>
    /// <param name="logger">Logger of the client</param>
    public AniListClient(HttpClient client, AniListRateLimiter rateLimiter, ILogger<AniListClient> logger)
    {
        _client = client;
        _rateLimiter = rateLimiter;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Searches for manga, light novels and one-shots
    /// </summary>
    /// <param name="query">Search text</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The best matches</returns>
    /// <exception cref="AniListException">AniList did not answer successfully</exception>
    public Task<IReadOnlyList<AniListMediaResponse>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        return ReportFailuresAsync<IReadOnlyList<AniListMediaResponse>>(async () =>
                                                                        {
                                                                            using (var response = await SendAsync(AniListQueries.Search, CreateVariables("search", query), null, cancellationToken))
                                                                            {
                                                                                var data = await ReadDataAsync<AniListSearchData>(response, cancellationToken);
                                                                                var media = data.Page?.Media ?? throw CreateMissingDataException();

                                                                                return media.OfType<AniListMedia>()
                                                                                            .Select(AniListMediaMapper.Map)
                                                                                            .ToList();
                                                                            }
                                                                        },
                                                                        cancellationToken);
    }

    /// <summary>
    /// Gets a single manga, light novel or one-shot
    /// </summary>
    /// <param name="id">Identifier of the media on AniList</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The media, or <see langword="null"/> if AniList does not know it or it is of another kind</returns>
    /// <exception cref="AniListException">AniList did not answer successfully</exception>
    public Task<AniListMediaResponse?> GetMediaAsync(int id, CancellationToken cancellationToken)
    {
        return ReportFailuresAsync(async () =>
                                   {
                                       using (var response = await SendAsync(AniListQueries.Media, CreateVariables("id", id), null, cancellationToken))
                                       {
                                           if (response.StatusCode == HttpStatusCode.NotFound)
                                           {
                                               return null;
                                           }

                                           var data = await ReadDataAsync<AniListMediaData>(response, cancellationToken);

                                           return AniListMediaMapper.Map(data.Media ?? throw CreateMissingDataException());
                                       }
                                   },
                                   cancellationToken);
    }

    /// <summary>
    /// Gets the account an access token belongs to
    /// </summary>
    /// <param name="accessToken">Access token of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The account</returns>
    /// <exception cref="AniListException">AniList did not answer successfully</exception>
    public Task<AniListAccount> GetViewerAsync(string accessToken, CancellationToken cancellationToken)
    {
        return ReportFailuresAsync(async () =>
                                   {
                                       using (var response = await SendAsync(AniListQueries.Viewer, new Dictionary<string, object>(), accessToken, cancellationToken))
                                       {
                                           var data = await ReadDataAsync<AniListViewerData>(response, cancellationToken);

                                           return data.Viewer is { Name: { } name } viewer
                                                      ? new AniListAccount
                                                        {
                                                            Id = viewer.Id,
                                                            Name = name,
                                                            AvatarUrl = viewer.Avatar?.Large
                                                        }
                                                      : throw CreateMissingDataException();
                                       }
                                   },
                                   cancellationToken);
    }

    /// <summary>
    /// Gets the complete manga list of an account
    /// </summary>
    /// <param name="userId">Identifier of the account on AniList</param>
    /// <param name="accessToken">Access token of the user, which also makes private entries visible</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The entries, one per medium</returns>
    /// <exception cref="AniListException">AniList did not answer successfully</exception>
    /// <remarks>
    /// The caller deletes what is not on the list. A response that could be incomplete is therefore a failure and never a shorter list.
    /// </remarks>
    public Task<IReadOnlyList<AniListListEntry>> GetMediaListAsync(int userId, string accessToken, CancellationToken cancellationToken)
    {
        return ReportFailuresAsync<IReadOnlyList<AniListListEntry>>(async () =>
                                                                    {
                                                                        var entries = new Dictionary<int, AniListListEntry>();
                                                                        var chunk = 1;

                                                                        while (await AddListChunkAsync(entries, userId, accessToken, chunk, cancellationToken))
                                                                        {
                                                                            chunk++;
                                                                        }

                                                                        return entries.Values.ToList();
                                                                    },
                                                                    cancellationToken);
    }

    /// <summary>
    /// Creates the variables of a query with a single one
    /// </summary>
    /// <param name="name">Name of the variable</param>
    /// <param name="value">Value of the variable</param>
    /// <returns>The variables</returns>
    private static Dictionary<string, object> CreateVariables(string name, object value)
    {
        return new Dictionary<string, object>
               {
                   [name] = value
               };
    }

    /// <summary>
    /// Creates the exception of a response without the requested data
    /// </summary>
    /// <returns>The exception</returns>
    private static AniListException CreateMissingDataException()
    {
        return new AniListException("The response of AniList does not contain the requested data.");
    }

    /// <summary>
    /// Checks whether AniList rejected a request because of its access token
    /// </summary>
    /// <param name="response">Response without success</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="true"/> if the token is invalid</returns>
    /// <remarks>
    /// AniList answers an invalid token with 400 as well. A faulty query has the same status code, but another message.
    /// </remarks>
    private static async Task<bool> IsTokenRejectedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.BadRequest)
        {
            return response.StatusCode == HttpStatusCode.Unauthorized;
        }

        try
        {
            await using (var content = await response.Content.ReadAsStreamAsync(cancellationToken))
            {
                var result = await JsonSerializer.DeserializeAsync<AniListResponse<object>>(content, JsonSerializerOptions.Web, cancellationToken);

                return result?.Errors?.Any(error => string.Equals(error?.Message, InvalidTokenMessage, StringComparison.OrdinalIgnoreCase)) == true;
            }
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Requests a chunk of the manga list of an account
    /// </summary>
    /// <param name="entries">Entries by the identifier of their medium, to which the ones of the chunk are added</param>
    /// <param name="userId">Identifier of the account on AniList</param>
    /// <param name="accessToken">Access token of the user</param>
    /// <param name="chunk">Number of the chunk, starting with 1</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="true"/> if there is another chunk</returns>
    /// <remarks>
    /// All lists are read, because an entry can be hidden from the status lists and then only occurs in custom ones. An entry that occurs in several lists has the same values in each of them.
    /// </remarks>
    private async Task<bool> AddListChunkAsync(Dictionary<int, AniListListEntry> entries, int userId, string accessToken, int chunk, CancellationToken cancellationToken)
    {
        var variables = new Dictionary<string, object>
                        {
                            ["userId"] = userId,
                            ["chunk"] = chunk,
                            ["perChunk"] = ListChunkSize
                        };

        using (var response = await SendAsync(AniListQueries.MediaList, variables, accessToken, cancellationToken))
        {
            var data = await ReadDataAsync<AniListMediaListData>(response, cancellationToken);

            if (data.MediaListCollection is not { HasNextChunk: { } hasNextChunk, Lists: { } lists })
            {
                throw CreateMissingDataException();
            }

            var isEmpty = true;

            foreach (var entry in lists.SelectMany(list => list?.Entries ?? throw CreateMissingDataException()))
            {
                entries.TryAdd(entry?.MediaId ?? throw CreateMissingDataException(), AniListListEntryMapper.Map(entry));
                isEmpty = false;
            }

            if (isEmpty && hasNextChunk)
            {
                throw CreateMissingDataException();
            }

            return hasNextChunk;
        }
    }

    /// <summary>
    /// Runs an operation, logs its failure and reports it as <see cref="AniListException"/>
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="operation">Operation</param>
    /// <param name="cancellationToken">Token of the caller, whose cancellation is not a failure</param>
    /// <returns>The result of the operation</returns>
    private async Task<TResult> ReportFailuresAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken)
    {
        try
        {
            return await operation();
        }
        catch (AniListException exception)
        {
            _logger.LogWarning(exception, "The request to AniList failed.");

            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutRejectedException or JsonException
                                          || (exception is OperationCanceledException && cancellationToken.IsCancellationRequested == false))
        {
            _logger.LogWarning(exception, "The request to AniList failed.");

            throw new AniListException("The request to AniList failed.", exception);
        }
    }

    /// <summary>
    /// Sends a GraphQL query
    /// </summary>
    /// <param name="query">GraphQL document</param>
    /// <param name="variables">Values of the variables of the document</param>
    /// <param name="accessToken">Access token of the user, or <see langword="null"/> for a query that needs none</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The response</returns>
    private async Task<HttpResponseMessage> SendAsync(string query, IReadOnlyDictionary<string, object> variables, string? accessToken, CancellationToken cancellationToken)
    {
        var body = new AniListRequest
                   {
                       Query = query,
                       Variables = variables
                   };

        using (var request = new HttpRequestMessage(HttpMethod.Post, string.Empty))
        {
            request.Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json");

            if (accessToken != null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            }

            _rateLimiter.StartDeadline(request);

            return await _client.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>
    /// Reads the data of a response
    /// </summary>
    /// <typeparam name="TData">Type of the data</typeparam>
    /// <param name="response">Response</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The data</returns>
    /// <exception cref="AniListException">The response is not successful or contains no data</exception>
    private async Task<TData> ReadDataAsync<TData>(HttpResponseMessage response, CancellationToken cancellationToken)
        where TData : class
    {
        if (response.IsSuccessStatusCode == false)
        {
            throw new AniListException($"AniList answered with status code {(int)response.StatusCode}.")
                  {
                      RetryAfter = response.StatusCode == HttpStatusCode.TooManyRequests
                                       ? _rateLimiter.GetRetryDelay(response)
                                       : null,
                      IsTokenInvalid = await IsTokenRejectedAsync(response, cancellationToken)
                  };
        }

        await using (var content = await response.Content.ReadAsStreamAsync(cancellationToken))
        {
            var result = await JsonSerializer.DeserializeAsync<AniListResponse<TData>>(content, JsonSerializerOptions.Web, cancellationToken);

            return result?.Data ?? throw CreateMissingDataException();
        }
    }

    #endregion // Methods
}