using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Edition with its series that can contain the volume with a scanned ISBN
/// </summary>
public sealed record EditionCandidate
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

    #endregion // Properties
}