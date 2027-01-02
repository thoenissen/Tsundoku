using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Answer to a request with commands
/// </summary>
public sealed class SyncCommandsAnswer
{
    #region Properties

    /// <summary>
    /// One result per command, in the order of the commands, or <see langword="null"/> if the server did not return the results
    /// </summary>
    /// <remarks>
    /// Without results it is unknown which of the commands were applied.
    /// </remarks>
    public IReadOnlyList<SyncCommandResult>? Results { get; init; }

    /// <summary>
    /// Whether the request was refused as malformed, which can mean that the server cannot read one of the commands
    /// </summary>
    public bool IsMalformed { get; init; }

    #endregion // Properties
}