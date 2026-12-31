using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Edition with its volumes that can be ordered
/// </summary>
public sealed record OrderableEdition
{
    #region Properties

    /// <summary>
    /// Series of the edition
    /// </summary>
    public required SeriesDto Series { get; init; }

    /// <summary>
    /// Edition
    /// </summary>
    public required EditionDto Edition { get; init; }

    /// <summary>
    /// Volumes that can be ordered, sorted by their number; at least one
    /// </summary>
    public required IReadOnlyList<VolumeDto> Volumes { get; init; }

    #endregion // Properties
}