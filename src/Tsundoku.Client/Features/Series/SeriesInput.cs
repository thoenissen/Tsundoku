using System.Globalization;

using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Values entered to edit a series
/// </summary>
public sealed class SeriesInput
{
    #region Properties

    /// <summary>
    /// Type of the series
    /// </summary>
    public SeriesType Type { get; set; }

    /// <summary>
    /// Romanized title
    /// </summary>
    public string? TitleRomaji { get; set; }

    /// <summary>
    /// English title, or blank if there is none
    /// </summary>
    public string? TitleEnglish { get; set; }

    /// <summary>
    /// Title in the original language, or blank if it is unknown
    /// </summary>
    public string? TitleNative { get; set; }

    /// <summary>
    /// Entered number of volumes according to AniList, or blank if it is unknown
    /// </summary>
    /// <remarks>
    /// The text is kept as entered, so that a text that is no number is reported instead of replaced by the previous number.
    /// </remarks>
    public string? VolumeCount { get; set; }

    /// <summary>
    /// Publication status, or <see langword="null"/> if it is unknown
    /// </summary>
    public PublicationStatus? PublicationStatus { get; set; }

    /// <summary>
    /// Whether <see cref="TitleRomaji"/> is present and not too long
    /// </summary>
    public bool IsTitleRomajiValid => string.IsNullOrWhiteSpace(TitleRomaji) == false && IsLengthValid(TitleRomaji);

    /// <summary>
    /// Whether <see cref="TitleEnglish"/> is not too long
    /// </summary>
    public bool IsTitleEnglishValid => IsLengthValid(TitleEnglish);

    /// <summary>
    /// Whether <see cref="TitleNative"/> is not too long
    /// </summary>
    public bool IsTitleNativeValid => IsLengthValid(TitleNative);

    /// <summary>
    /// Whether <see cref="VolumeCount"/> is blank or an allowed number
    /// </summary>
    public bool IsVolumeCountValid => string.IsNullOrWhiteSpace(VolumeCount) || ParseVolumeCount() != null;

    /// <summary>
    /// Whether all values are valid
    /// </summary>
    public bool IsValid => IsTitleRomajiValid && IsTitleEnglishValid && IsTitleNativeValid && IsVolumeCountValid;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the input for editing a series
    /// </summary>
    /// <param name="series">Series</param>
    /// <returns>The input with the values of the series</returns>
    public static SeriesInput FromSeries(SeriesDto series)
    {
        return new SeriesInput
               {
                   Type = series.Type,
                   TitleRomaji = series.TitleRomaji,
                   TitleEnglish = series.TitleEnglish,
                   TitleNative = series.TitleNative,
                   VolumeCount = series.AniListVolumeCount?.ToString(CultureInfo.InvariantCulture),
                   PublicationStatus = series.PublicationStatus
               };
    }

    /// <summary>
    /// Converts <see cref="VolumeCount"/> to a number
    /// </summary>
    /// <returns>The number of volumes, or <see langword="null"/> if the text is blank or no allowed number</returns>
    public int? ParseVolumeCount()
    {
        return int.TryParse(VolumeCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
               && count >= 0
                   ? count
                   : null;
    }

    /// <summary>
    /// Checks the length of a title
    /// </summary>
    /// <param name="title">Title</param>
    /// <returns><see langword="true"/> if the title is missing or not too long without the surrounding whitespace, which is not stored</returns>
    private static bool IsLengthValid(string? title)
    {
        return (title?.Trim().Length ?? 0) <= SeriesLimits.TitleLength;
    }

    #endregion // Methods
}