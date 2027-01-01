using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Scan;

/// <summary>
/// Completes an unresolved scan after its ISBN was assigned to a volume
/// </summary>
/// <remarks>
/// The command does not assign the ISBN itself. It is rejected with <see cref="SyncCommandError.IsbnMismatch"/> if the volume does not have
/// the ISBN of the scan, so the scan stays open if the assignment before it was rejected.
/// </remarks>
public sealed record ResolveUnresolvedScanCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// Identifier of the volume that has the ISBN of the scan
    /// </summary>
    public required Guid VolumeId { get; init; }

    #endregion // Properties
}