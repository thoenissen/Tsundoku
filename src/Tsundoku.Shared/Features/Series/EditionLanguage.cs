using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Language of an edition
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EditionLanguage>))]
public enum EditionLanguage
{
    /// <summary>
    /// German
    /// </summary>
    De,

    /// <summary>
    /// English
    /// </summary>
    En
}