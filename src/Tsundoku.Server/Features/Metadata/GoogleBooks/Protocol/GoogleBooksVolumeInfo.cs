namespace Tsundoku.Server.Features.Metadata.GoogleBooks.Protocol;

/// <summary>
/// Bibliographic data of a book
/// </summary>
internal sealed class GoogleBooksVolumeInfo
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
    /// Publisher
    /// </summary>
    public string? Publisher { get; init; }

    /// <summary>
    /// Release date, which can consist of the year or of year and month only
    /// </summary>
    public string? PublishedDate { get; init; }

    /// <summary>
    /// Numbers of the book, for example its ISBNs
    /// </summary>
    public IReadOnlyList<GoogleBooksIdentifier?>? IndustryIdentifiers { get; init; }

    /// <summary>
    /// Addresses of the cover
    /// </summary>
    public GoogleBooksImageLinks? ImageLinks { get; init; }

    #endregion // Properties
}