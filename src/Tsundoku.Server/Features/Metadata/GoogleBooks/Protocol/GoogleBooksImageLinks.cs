namespace Tsundoku.Server.Features.Metadata.GoogleBooks.Protocol;

/// <summary>
/// Addresses of a cover
/// </summary>
internal sealed class GoogleBooksImageLinks
{
    #region Properties

    /// <summary>
    /// Address of the largest image a search returns
    /// </summary>
    public string? Thumbnail { get; init; }

    #endregion // Properties
}