using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Command carrying all editable values of a series
/// </summary>
public abstract record SeriesDataCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// Type of the series
    /// </summary>
    public required SeriesType Type { get; init; }

    /// <summary>
    /// Romanized title
    /// </summary>
    public required string TitleRomaji { get; init; }

    /// <summary>
    /// English title, or <see langword="null"/> if there is none
    /// </summary>
    public string? TitleEnglish { get; init; }

    /// <summary>
    /// Title in the original language, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? TitleNative { get; init; }

    /// <summary>
    /// Number of volumes according to AniList, or <see langword="null"/> if it is unknown
    /// </summary>
    public int? AniListVolumeCount { get; init; }

    /// <summary>
    /// Publication status, or <see langword="null"/> if it is unknown
    /// </summary>
    public PublicationStatus? PublicationStatus { get; init; }

    #endregion // Properties
}