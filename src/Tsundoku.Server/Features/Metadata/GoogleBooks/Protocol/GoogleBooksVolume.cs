namespace Tsundoku.Server.Features.Metadata.GoogleBooks.Protocol;

/// <summary>
/// Book
/// </summary>
internal sealed class GoogleBooksVolume
{
    #region Properties

    /// <summary>
    /// Bibliographic data of the book
    /// </summary>
    public GoogleBooksVolumeInfo? VolumeInfo { get; init; }

    #endregion // Properties
}