using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Changes the status of a volume
/// </summary>
/// <remarks>
/// Changing the status of several volumes takes one command per volume, so every volume keeps its own version and result.
/// </remarks>
public sealed record SetVolumeStatusCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// New status
    /// </summary>
    public required VolumeStatus Status { get; init; }

    /// <summary>
    /// Point in time of the receipt, or <see langword="null"/> to use the one at which the server applies the command
    /// </summary>
    /// <remarks>
    /// It is only regarded if the volume becomes received. The client sets it, because the command can be sent long after the action. The server uses at most its own time.
    /// </remarks>
    public DateTimeOffset? ReceivedAt { get; init; }

    #endregion // Properties
}