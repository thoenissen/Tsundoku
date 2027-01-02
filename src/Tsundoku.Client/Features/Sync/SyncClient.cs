using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Accesses the synchronization API of the server
/// </summary>
/// <remarks>
/// Only <see cref="SyncService"/> uses this class. Components read from the <see cref="CollectionStore"/> and write through the <see cref="CommandDispatcher"/>.
/// </remarks>
public sealed class SyncClient
{
    #region Constants

    /// <summary>
    /// Path of the synchronization API
    /// </summary>
    private const string Path = "api/sync";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    public SyncClient(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the entities changed since a cursor
    /// </summary>
    /// <param name="since">Cursor of the last response, or <c>0</c> to get the whole collection</param>
    /// <param name="databaseId">Identifier of the database in the last response, or <see langword="null"/> if it is not known</param>
    /// <returns>The changes, or <see langword="null"/> if the server did not return them</returns>
    public async Task<SyncChangesResponse?> GetChangesAsync(long since, string? databaseId)
    {
        var database = databaseId == null
                           ? string.Empty
                           : $"&database={Uri.EscapeDataString(databaseId)}";
        var response = await ReadAsync<SyncChangesResponse>(() => _client.GetAsync(FormattableString.Invariant($"{Path}/changes?since={since}{database}")));

        return response is { Series: not null, Editions: not null, Volumes: not null }
                   ? response
                   : null;
    }

    /// <summary>
    /// Sends commands
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>The answer</returns>
    public async Task<SyncCommandsAnswer> SendAsync(IReadOnlyList<SyncCommand> commands)
    {
        var request = new SyncCommandsRequest
                      {
                          Commands = commands
                      };

        var isMalformed = false;
        var response = await ReadAsync<SyncCommandsResponse>(async () =>
                                                             {
                                                                 var message = await _client.PostAsJsonAsync($"{Path}/commands", request);

                                                                 isMalformed = message.StatusCode == HttpStatusCode.BadRequest;

                                                                 return message;
                                                             });

        return new SyncCommandsAnswer
               {
                   Results = response?.Results is { } results
                             && results.Select(result => result?.CommandId).SequenceEqual(commands.Select(command => (Guid?)command.CommandId))
                                 ? results
                                 : null,
                   IsMalformed = isMalformed
               };
    }

    /// <summary>
    /// Sends a request and reads the body of the response
    /// </summary>
    /// <typeparam name="TResponse">Type of the body</typeparam>
    /// <param name="send">Sends the request</param>
    /// <returns>The body, or <see langword="null"/> if the request failed or the body cannot be read</returns>
    private static async Task<TResponse?> ReadAsync<TResponse>(Func<Task<HttpResponseMessage>> send)
        where TResponse : class
    {
        try
        {
            using (var response = await send())
            {
                return response.IsSuccessStatusCode
                           ? await response.Content.ReadFromJsonAsync<TResponse>()
                           : null;
            }
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException)
        {
            // The timeout of the client cancels the request.
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    #endregion // Methods
}