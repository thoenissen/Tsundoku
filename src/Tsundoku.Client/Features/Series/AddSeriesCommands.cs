using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Builds the commands that create a series from a search result of AniList
/// </summary>
public static class AddSeriesCommands
{
    #region Methods

    /// <summary>
    /// Gets the title under which a search result is stored and shown
    /// </summary>
    /// <param name="media">Search result</param>
    /// <returns>The romanized title, or else the English or the native one; <see langword="null"/> if there is no title at all</returns>
    public static string? GetMainTitle(AniListMediaResponse media)
    {
        return new[] { media.TitleRomaji, media.TitleEnglish, media.TitleNative }.FirstOrDefault(title => string.IsNullOrWhiteSpace(title) == false);
    }

    /// <summary>
    /// Creates the commands for a series, its first edition and the volumes starting with number 1
    /// </summary>
    /// <param name="media">Search result, which must have a title</param>
    /// <param name="input">Valid input</param>
    /// <param name="coverImageId">Identifier of the stored cover, or <see langword="null"/> to create the series without a cover</param>
    /// <returns>The commands in the order in which they have to be executed; the first one creates the series</returns>
    public static IReadOnlyList<SyncCommand> Create(AniListMediaResponse media, EditionInput input, Guid? coverImageId)
    {
        var series = new CreateSeriesCommand
                     {
                         EntityId = Guid.CreateVersion7(),
                         BaseVersion = 0,
                         AniListMediaId = media.Id,
                         Type = media.Type,
                         TitleRomaji = GetMainTitle(media) ?? string.Empty,
                         TitleEnglish = media.TitleEnglish,
                         TitleNative = media.TitleNative,
                         CoverImageId = coverImageId,
                         AniListVolumeCount = media.VolumeCount,
                         PublicationStatus = media.PublicationStatus
                     };

        return [series, .. EditionCommands.Create(series.EntityId, input)];
    }

    #endregion // Methods
}