using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Scan;

/// <summary>
/// Scanned ISBN no volume had at the time of the scan
/// </summary>
/// <remarks>
/// The user who scanned the book is not part of it: every user sees all scans, and no page shows who made them.
/// </remarks>
public sealed record UnresolvedScanDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Scanned ISBN-13 without separators
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Point in time of the scan
    /// </summary>
    public required DateTimeOffset ScannedAt { get; init; }

    /// <summary>
    /// Identifier of the <see cref="VolumeDto"/> the ISBN was assigned to, or <see langword="null"/> as long as the scan is unresolved
    /// </summary>
    public Guid? ResolvedVolumeId { get; init; }

    #endregion // Properties
}