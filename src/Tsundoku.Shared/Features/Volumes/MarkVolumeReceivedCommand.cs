using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Marks a volume as received, with or without an order
/// </summary>
/// <remarks>
/// The effect is the same as setting the status to <see cref="VolumeStatus.Received"/> with <see cref="SetVolumeStatusCommand"/>.
/// </remarks>
public sealed record MarkVolumeReceivedCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// Point in time of the receipt, or <see langword="null"/> to use the one at which the server applies the command
    /// </summary>
    /// <remarks>
    /// The client sets it, because the command can be sent long after the action. The server uses at most its own time.
    /// </remarks>
    public DateTimeOffset? ReceivedAt { get; init; }

    #endregion // Properties
}