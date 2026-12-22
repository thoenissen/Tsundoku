namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Creates a series
/// </summary>
public sealed record CreateSeriesCommand : SeriesDataCommand
{
    #region Properties

    /// <summary>
    /// Identifier of the medium on AniList, which cannot be changed later
    /// </summary>
    public required int AniListMediaId { get; init; }

    #endregion // Properties
}