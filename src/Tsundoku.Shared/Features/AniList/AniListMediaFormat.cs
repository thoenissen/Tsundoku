using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.AniList;

/// <summary>
/// Formats of the AniList media a series can be created from
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AniListMediaFormat>))]
public enum AniListMediaFormat
{
    /// <summary>
    /// Manga with more than one chapter
    /// </summary>
    Manga,

    /// <summary>
    /// Light novel
    /// </summary>
    Novel,

    /// <summary>
    /// Manga with a single chapter
    /// </summary>
    OneShot
}