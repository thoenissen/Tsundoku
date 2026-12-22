using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Types of a series
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SeriesType>))]
public enum SeriesType
{
    /// <summary>
    /// Manga
    /// </summary>
    Manga,

    /// <summary>
    /// Light novel
    /// </summary>
    LightNovel
}