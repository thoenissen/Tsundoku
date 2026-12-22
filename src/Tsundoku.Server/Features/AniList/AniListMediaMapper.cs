using Tsundoku.Server.Features.AniList.Protocol;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Maps media of AniList to the terms of Tsundoku
/// </summary>
internal static class AniListMediaMapper
{
    #region Methods

    /// <summary>
    /// Maps a media
    /// </summary>
    /// <param name="media">Media returned by AniList</param>
    /// <returns>The mapped media</returns>
    /// <exception cref="AniListException">The media has a format that was not requested</exception>
    public static AniListMediaResponse Map(AniListMedia media)
    {
        var format = MapFormat(media.Format);

        return new AniListMediaResponse
               {
                   Id = media.Id,
                   Type = format == AniListMediaFormat.Novel
                              ? SeriesType.LightNovel
                              : SeriesType.Manga,
                   Format = format,
                   TitleRomaji = media.Title?.Romaji,
                   TitleEnglish = media.Title?.English,
                   TitleNative = media.Title?.Native,
                   CoverImageUrl = MapCover(media.CoverImage),
                   VolumeCount = media.Volumes,
                   PublicationStatus = MapStatus(media.Status)
               };
    }

    /// <summary>
    /// Maps the cover of a media to the path of the application that serves it
    /// </summary>
    /// <param name="coverImage">Addresses returned by AniList</param>
    /// <returns>The path of the largest version whose address has the known format, or <see langword="null"/> if there is none</returns>
    private static string? MapCover(AniListCoverImage? coverImage)
    {
        var reference = AniListCoverReference.TryParseSourceUrl(coverImage?.ExtraLarge) ?? AniListCoverReference.TryParseSourceUrl(coverImage?.Large);

        return reference?.Path;
    }

    /// <summary>
    /// Maps the format of a media
    /// </summary>
    /// <param name="format">Value of the AniList enum <c>MediaFormat</c></param>
    /// <returns>The format</returns>
    /// <exception cref="AniListException">The format was not requested</exception>
    private static AniListMediaFormat MapFormat(string? format)
    {
        return format switch
               {
                   "MANGA" => AniListMediaFormat.Manga,
                   "NOVEL" => AniListMediaFormat.Novel,
                   "ONE_SHOT" => AniListMediaFormat.OneShot,
                   _ => throw new AniListException("AniList returned a media with an unexpected format.")
               };
    }

    /// <summary>
    /// Maps the publication status of a media
    /// </summary>
    /// <param name="status">Value of the AniList enum <c>MediaStatus</c></param>
    /// <returns>The publication status, or <see langword="null"/> if it is missing or unknown</returns>
    private static PublicationStatus? MapStatus(string? status)
    {
        return status switch
               {
                   "NOT_YET_RELEASED" => PublicationStatus.NotYetReleased,
                   "RELEASING" => PublicationStatus.Releasing,
                   "FINISHED" => PublicationStatus.Finished,
                   "HIATUS" => PublicationStatus.Hiatus,
                   "CANCELLED" => PublicationStatus.Cancelled,
                   _ => null
               };
    }

    #endregion // Methods
}