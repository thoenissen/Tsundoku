using System.Text.Json;

using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Features.Sync;

/// <summary>
/// API endpoints of the synchronization between the clients and the server
/// </summary>
public static class SyncEndpoints
{
    #region Methods

    /// <summary>
    /// Maps the synchronization endpoints below <c>/api/sync</c>
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the synchronization endpoints</returns>
    public static RouteGroupBuilder MapSyncEndpoints(this RouteGroupBuilder api)
    {
        var sync = api.MapGroup("/sync");

        sync.MapGet("/changes", GetChangesAsync);
        sync.MapPost("/commands", ExecuteCommandsAsync);

        return sync;
    }

    /// <summary>
    /// Gets the entities changed since a cursor
    /// </summary>
    /// <param name="since">Cursor of the last response, or <see langword="null"/> to get the whole collection</param>
    /// <param name="database">Identifier of the database in the last response, or <see langword="null"/> if the client does not know it</param>
    /// <param name="changeFeedService">Provides the changes</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The changed entities and the new cursor, or the whole collection if the cursor does not belong to the database</returns>
    private static async Task<IResult> GetChangesAsync(long? since, string? database, ChangeFeedService changeFeedService, CancellationToken cancellationToken)
    {
        return Results.Ok(await changeFeedService.GetChangesAsync(since ?? 0, database, cancellationToken));
    }

    /// <summary>
    /// Executes the commands of a request
    /// </summary>
    /// <param name="request">Current request carrying the commands</param>
    /// <param name="executor">Executes the commands</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>200 with one result per command; 415 for an unsupported content type or charset and 400 for a malformed body, of which no command is executed</returns>
    /// <remarks>
    /// The body is read here instead of being bound to a parameter, because a command without a valid type would otherwise end as a server error.
    /// </remarks>
    private static async Task<IResult> ExecuteCommandsAsync(HttpRequest request, SyncCommandExecutor executor, CancellationToken cancellationToken)
    {
        if (request.HasJsonContentType() == false)
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        SyncCommandsRequest? body;

        try
        {
            body = await request.ReadFromJsonAsync<SyncCommandsRequest>(cancellationToken);
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }
        catch (NotSupportedException)
        {
            return Results.BadRequest();
        }
        catch (InvalidOperationException)
        {
            // The content type names a charset the server does not know.
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        // The deserializer accepts null for a list and its entries, although both are declared as not nullable.
        if (body?.Commands is not { } commands
            || commands.Any(command => command is null))
        {
            return Results.BadRequest();
        }

        return Results.Ok(new SyncCommandsResponse
                          {
                              Results = await executor.ExecuteAsync(commands, cancellationToken)
                          });
    }

    #endregion // Methods
}