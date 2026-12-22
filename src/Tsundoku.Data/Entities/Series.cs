using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Data.Entities;

/// <summary>
/// Manga or light novel series, linked to a medium on AniList
/// </summary>
public class Series : EntityBase
{
    #region Properties

    /// <summary>
    /// Identifier of the medium on AniList, unique among the series that are not deleted
    /// </summary>
    public required int AniListMediaId { get; set; }

    /// <summary>
    /// Type of the series
    /// </summary>
    public required SeriesType Type { get; set; }

    /// <summary>
    /// Romanized title
    /// </summary>
    public required string TitleRomaji { get; set; }

    /// <summary>
    /// English title, or <see langword="null"/> if there is none
    /// </summary>
    public string? TitleEnglish { get; set; }

    /// <summary>
    /// Title in the original language, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? TitleNative { get; set; }

    /// <summary>
    /// Identifier of the <see cref="CoverImage"/>, or <see langword="null"/> if the series has no cover
    /// </summary>
    public Guid? CoverImageId { get; set; }

    /// <summary>
    /// Number of volumes according to AniList, or <see langword="null"/> if it is unknown
    /// </summary>
    public int? AniListVolumeCount { get; set; }

    /// <summary>
    /// Publication status, or <see langword="null"/> if it is unknown
    /// </summary>
    public PublicationStatus? PublicationStatus { get; set; }

    #endregion // Properties
}