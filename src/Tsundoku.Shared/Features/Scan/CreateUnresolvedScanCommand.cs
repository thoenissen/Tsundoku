using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Scan;

/// <summary>
/// Keeps a scanned ISBN no volume has, so that it can be assigned later
/// </summary>
/// <remarks>
/// Several scans can have the same ISBN, because two devices may scan the same book without knowing about each other.
/// </remarks>
public sealed record CreateUnresolvedScanCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// Scanned ISBN-13 without separators
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Point in time of the scan, which can be earlier than the one of the command
    /// </summary>
    public required DateTimeOffset ScannedAt { get; init; }

    #endregion // Properties
}