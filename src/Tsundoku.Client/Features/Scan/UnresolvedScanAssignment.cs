using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Assignment of an ISBN to a volume that is running or that the server did not answer. Only the <see cref="UnresolvedScanQueue"/> and the
/// <see cref="VolumeAssigner"/> change it.
/// </summary>
public sealed class UnresolvedScanAssignment
{
    #region Properties

    /// <summary>
    /// Identifier of the changed or created volume
    /// </summary>
    public required Guid VolumeId { get; init; }

    /// <summary>
    /// Whether the volume should get the cover found by the lookup
    /// </summary>
    public required bool IsCoverExpected { get; init; }

    /// <summary>
    /// Point in time of the scan, which can no longer be read from the collection once it shows the scan as resolved
    /// </summary>
    public required DateTimeOffset ScannedAt { get; init; }

    /// <summary>
    /// Commands of the assignment, starting with the one of the volume, which are kept to send the same instances again
    /// </summary>
    public IReadOnlyList<SyncCommand> Commands { get; set; } = [];

    /// <summary>
    /// Identifier of the stored cover an existing volume gets after the ISBN, or <see langword="null"/> if there is none. The cover of a
    /// created volume is part of <see cref="Commands"/>
    /// </summary>
    public Guid? CoverImageId { get; set; }

    /// <summary>
    /// Whether the assignment is not answered yet
    /// </summary>
    public bool IsRunning { get; set; } = true;

    #endregion // Properties
}