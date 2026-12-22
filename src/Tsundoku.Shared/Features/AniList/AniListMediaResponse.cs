using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Shared.Features.AniList;

/// <summary>
/// Manga, light novel or one-shot found on AniList
/// </summary>
public sealed class AniListMediaResponse
{
    #region Properties

    /// <summary>
    /// Identifier of the media on AniList
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Type of the series created from the media
    /// </summary>
    public required SeriesType Type { get; init; }

    /// <summary>
    /// Format of the media on AniList
    /// </summary>
    public required AniListMediaFormat Format { get; init; }

    /// <summary>
    /// Romanized title, or <see langword="null"/> if AniList does not know it
    /// </summary>
    public string? TitleRomaji { get; init; }

    /// <summary>
    /// English title, or <see langword="null"/> if AniList does not know it
    /// </summary>
    public string? TitleEnglish { get; init; }

    /// <summary>
    /// Title in the original language, or <see langword="null"/> if AniList does not know it
    /// </summary>
    public string? TitleNative { get; init; }

    /// <summary>
    /// Path of the application that serves the largest available cover image, or <see langword="null"/> if there is none
    /// </summary>
    public string? CoverImageUrl { get; init; }

    /// <summary>
    /// Number of volumes, or <see langword="null"/> if it is unknown, for example because the series is still being published
    /// </summary>
    public int? VolumeCount { get; init; }

    /// <summary>
    /// State of the original publication, or <see langword="null"/> if it is unknown
    /// </summary>
    public PublicationStatus? PublicationStatus { get; init; }

    #endregion // Properties
}