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

    /// <summary>
    /// Identifier of the cover image, which must already be stored on the server, or <see langword="null"/> to create the series without a cover
    /// </summary>
    public Guid? CoverImageId { get; init; }

    #endregion // Properties
}