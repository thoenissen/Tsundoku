namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Assignment of an ISBN to a volume that the server has not answered yet. Only the <see cref="UnresolvedScanTracker"/> and the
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
    /// Point in time of the scan, which can no longer be read from the collection if somebody else dismisses the scan
    /// </summary>
    public required DateTimeOffset ScannedAt { get; init; }

    /// <summary>
    /// Point in time at which the user confirmed the assignment, which is the one of the receipt
    /// </summary>
    public required DateTimeOffset ConfirmedAt { get; init; }

    /// <summary>
    /// Whether the first attempt to send the assignment was not answered
    /// </summary>
    public bool IsWaiting { get; set; }

    #endregion // Properties
}