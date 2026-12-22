using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Entities changed since a cursor, including deleted ones
/// </summary>
public sealed class SyncChangesResponse
{
    #region Properties

    /// <summary>
    /// Changed series
    /// </summary>
    public required IReadOnlyList<SeriesDto> Series { get; init; }

    /// <summary>
    /// Changed editions
    /// </summary>
    public required IReadOnlyList<EditionDto> Editions { get; init; }

    /// <summary>
    /// Changed volumes
    /// </summary>
    public required IReadOnlyList<VolumeDto> Volumes { get; init; }

    /// <summary>
    /// Cursor of the next request, which then returns only later changes
    /// </summary>
    public required long Cursor { get; init; }

    #endregion // Properties
}