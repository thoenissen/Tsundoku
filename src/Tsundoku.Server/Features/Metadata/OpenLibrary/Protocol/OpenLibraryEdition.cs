using System.Text.Json.Serialization;

namespace Tsundoku.Server.Features.Metadata.OpenLibrary.Protocol;

/// <summary>
/// Edition of a book
/// </summary>
internal sealed class OpenLibraryEdition
{
    #region Properties

    /// <summary>
    /// Title
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// Subtitle
    /// </summary>
    public string? Subtitle { get; init; }

    /// <summary>
    /// Publishers
    /// </summary>
    public IReadOnlyList<string?>? Publishers { get; init; }

    /// <summary>
    /// Release date as free text
    /// </summary>
    [JsonPropertyName("publish_date")]
    public string? PublishDate { get; init; }

    /// <summary>
    /// Identifiers of the covers; a deleted cover is not a positive number
    /// </summary>
    public IReadOnlyList<long?>? Covers { get; init; }

    #endregion // Properties
}