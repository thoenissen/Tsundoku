namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Results of the commands of a request
/// </summary>
public sealed class SyncCommandsResponse
{
    #region Properties

    /// <summary>
    /// One result per command, in the order of the request
    /// </summary>
    public required IReadOnlyList<SyncCommandResult> Results { get; init; }

    #endregion // Properties
}