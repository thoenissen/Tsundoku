using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Builds the commands that change a series
/// </summary>
/// <remarks>
/// Every command is based on the version of the series the user has seen, so that the server recognizes a conflict.
/// </remarks>
public static class SeriesCommands
{
    #region Methods

    /// <summary>
    /// Creates the command that replaces the values of a series except its cover
    /// </summary>
    /// <param name="series">Series in the version the user has seen</param>
    /// <param name="input">Valid input</param>
    /// <returns>The command</returns>
    public static UpdateSeriesCommand Update(SeriesDto series, SeriesInput input)
    {
        return new UpdateSeriesCommand
               {
                   EntityId = series.Id,
                   BaseVersion = series.Version,
                   Type = input.Type,
                   TitleRomaji = input.TitleRomaji?.Trim() ?? string.Empty,
                   TitleEnglish = GetOptionalTitle(input.TitleEnglish),
                   TitleNative = GetOptionalTitle(input.TitleNative),
                   AniListVolumeCount = input.ParseVolumeCount(),
                   PublicationStatus = input.PublicationStatus
               };
    }

    /// <summary>
    /// Creates the command that assigns, replaces or removes the cover of a series
    /// </summary>
    /// <param name="series">Series in the version the user has seen</param>
    /// <param name="coverImageId">Identifier of a stored cover image, or <see langword="null"/> to remove the cover</param>
    /// <returns>The command</returns>
    public static SetSeriesCoverCommand SetCover(SeriesDto series, Guid? coverImageId)
    {
        return new SetSeriesCoverCommand
               {
                   EntityId = series.Id,
                   BaseVersion = series.Version,
                   CoverImageId = coverImageId
               };
    }

    /// <summary>
    /// Creates the command that deletes a series with its editions and volumes
    /// </summary>
    /// <param name="series">Series in the version the user has seen</param>
    /// <returns>The command</returns>
    public static DeleteSeriesCommand Delete(SeriesDto series)
    {
        return new DeleteSeriesCommand
               {
                   EntityId = series.Id,
                   BaseVersion = series.Version
               };
    }

    /// <summary>
    /// Gets an optional title to store
    /// </summary>
    /// <param name="title">Entered title</param>
    /// <returns>The title without surrounding whitespace, or <see langword="null"/> if it was left blank</returns>
    private static string? GetOptionalTitle(string? title)
    {
        return string.IsNullOrWhiteSpace(title)
                   ? null
                   : title.Trim();
    }

    #endregion // Methods
}