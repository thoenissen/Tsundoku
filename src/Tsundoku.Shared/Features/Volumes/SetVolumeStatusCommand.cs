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

    #endregion // Properties
}