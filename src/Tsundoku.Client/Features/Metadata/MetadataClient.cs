using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Client.Features.Metadata;

/// <summary>
/// Looks up the metadata of an ISBN through the server and stores the cover found by the lookup
/// </summary>
/// <remarks>
/// Pages may use this class: the metadata are not part of the collection, and storing a cover does not change the collection either, only
/// the command that refers to the cover does.
/// </remarks>
public sealed class MetadataClient
{
    #region Constants

    /// <summary>
    /// Path of the lookup
    /// </summary>
    private const string LookupPath = "api/metadata/isbn";

    /// <summary>
    /// Path of the covers
    /// </summary>
    private const string CoversPath = "api/metadata/covers";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    public MetadataClient(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the path that serves the cover found by the lookup
    /// </summary>
    /// <param name="isbn">Valid ISBN-13 without separators</param>
    /// <returns>The path, which an image element can load</returns>
    public static string GetCoverPath(string isbn)
    {
        return $"{CoversPath}/{isbn}";
    }

    /// <summary>
    /// Looks up an ISBN
    /// </summary>
    /// <param name="isbn">Valid ISBN-13 without separators</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The result</returns>
    public async Task<IsbnLookupResult> LookupAsync(string isbn, CancellationToken cancellationToken)
    {
        try
        {
            using (var response = await _client.GetAsync($"{LookupPath}/{isbn}", cancellationToken))
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return CreateResult(IsbnLookupStatus.Unknown);
                }

                if (response.IsSuccessStatusCode == false)
                {
                    return CreateResult(IsbnLookupStatus.Failed);
                }

                var metadata = await response.Content.ReadFromJsonAsync<IsbnMetadataResponse>(cancellationToken);

                return metadata == null
                           ? CreateResult(IsbnLookupStatus.Failed)
                           : new IsbnLookupResult
                             {
                                 Status = IsbnLookupStatus.Found,
                                 Metadata = metadata
                             };
            }
        }
        catch (HttpRequestException)
        {
            return CreateResult(IsbnLookupStatus.Failed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested == false)
        {
            // The timeout of the client cancels the request.
            return CreateResult(IsbnLookupStatus.Failed);
        }
        catch (JsonException)
        {
            return CreateResult(IsbnLookupStatus.Failed);
        }
        catch (NotSupportedException)
        {
            return CreateResult(IsbnLookupStatus.Failed);
        }
    }

    /// <summary>
    /// Stores the cover found by the lookup on the server, so that a command can refer to it
    /// </summary>
    /// <param name="isbn">Valid ISBN-13 without separators</param>
    /// <param name="id">Identifier (UUID v7) of the stored cover</param>
    /// <returns><see langword="true"/> if the cover is stored</returns>
    public async Task<bool> StoreCoverAsync(string isbn, Guid id)
    {
        try
        {
            using (var response = await _client.PutAsync($"{GetCoverPath(isbn)}/{id}", null))
            {
                return response.StatusCode is HttpStatusCode.Created or HttpStatusCode.NoContent;
            }
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (OperationCanceledException)
        {
            // The timeout of the client cancels the request.
            return false;
        }
    }

    /// <summary>
    /// Creates a result without metadata
    /// </summary>
    /// <param name="status">Outcome of the lookup</param>
    /// <returns>The result</returns>
    private static IsbnLookupResult CreateResult(IsbnLookupStatus status)
    {
        return new IsbnLookupResult
               {
                   Status = status
               };
    }

    #endregion // Methods
}