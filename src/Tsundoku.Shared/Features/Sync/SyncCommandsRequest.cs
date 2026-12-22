namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Commands sent to the server in one request
/// </summary>
/// <remarks>
/// The commands are executed one after another. Each command is atomic, the request is not.
/// </remarks>
public sealed class SyncCommandsRequest
{
    #region Properties

    /// <summary>
    /// Commands in the order in which they are executed
    /// </summary>
    public required IReadOnlyList<SyncCommand> Commands { get; init; }

    #endregion // Properties
}