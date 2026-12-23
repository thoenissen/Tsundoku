using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Series in the overview of the collection
/// </summary>
public sealed record SeriesOverviewEntry
{
    #region Properties

    /// <summary>
    /// Series
    /// </summary>
    public required SeriesDto Series { get; init; }

    /// <summary>
    /// Volumes per language, in the order of the languages
    /// </summary>
    public required IReadOnlyList<SeriesLanguageVolumes> Languages { get; init; }

    #endregion // Properties
}