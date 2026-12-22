namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Result of a command
/// </summary>
public sealed record SyncCommandResult
{
    #region Properties

    /// <summary>
    /// Identifier of the command
    /// </summary>
    public required Guid CommandId { get; init; }

    /// <summary>
    /// Outcome of the command
    /// </summary>
    public required SyncCommandStatus Status { get; init; }

    /// <summary>
    /// Reason of the rejection if <see cref="Status"/> is <see cref="SyncCommandStatus.Rejected"/>; otherwise <see langword="null"/>
    /// </summary>
    public SyncCommandError? Error { get; init; }

    #endregion // Properties
}