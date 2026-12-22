using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Creates search results for the tests of adding a series
/// </summary>
public static class AddSeriesTestData
{
    #region Constants

    /// <summary>
    /// Identifier of the medium on AniList
    /// </summary>
    public const int AniListMediaId = 30002;

    /// <summary>
    /// Path of the cover
    /// </summary>
    public const string CoverPath = "/api/anilist/covers/large/bx30002-AbC123.jpg";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Creates a search result with a value in every field
    /// </summary>
    /// <param name="titleRomaji">Romanized title</param>
    /// <param name="titleEnglish">English title</param>
    /// <param name="titleNative">Title in the original language</param>
    /// <param name="id">Identifier of the medium on AniList</param>
    /// <returns>The search result</returns>
    public static AniListMediaResponse CreateMedia(string? titleRomaji = "Romaji", string? titleEnglish = "English", string? titleNative = "Native", int id = AniListMediaId)
    {
        return new AniListMediaResponse
               {
                   Id = id,
                   Type = SeriesType.LightNovel,
                   Format = AniListMediaFormat.Novel,
                   TitleRomaji = titleRomaji,
                   TitleEnglish = titleEnglish,
                   TitleNative = titleNative,
                   CoverImageUrl = CoverPath,
                   VolumeCount = 12,
                   PublicationStatus = PublicationStatus.Hiatus
               };
    }

    #endregion // Methods
}