namespace Tsundoku.Server.Features.Metadata.GoogleBooks.Protocol;

/// <summary>
/// Number of a book
/// </summary>
internal sealed class GoogleBooksIdentifier
{
    #region Properties

    /// <summary>
    /// Value, for example an ISBN-13
    /// </summary>
    public string? Identifier { get; init; }

    #endregion // Properties
}