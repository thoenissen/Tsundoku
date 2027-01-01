using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Metadata;

/// <summary>
/// Sources of the metadata of a volume
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<MetadataSource>))]
public enum MetadataSource
{
    /// <summary>
    /// Deutsche Nationalbibliothek (German National Library)
    /// </summary>
    Dnb,

    /// <summary>
    /// Google Books
    /// </summary>
    GoogleBooks,

    /// <summary>
    /// Open Library
    /// </summary>
    OpenLibrary
}