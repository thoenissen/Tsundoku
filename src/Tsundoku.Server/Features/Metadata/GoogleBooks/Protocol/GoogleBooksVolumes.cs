namespace Tsundoku.Server.Features.Metadata.GoogleBooks.Protocol;

/// <summary>
/// Answer to a search
/// </summary>
internal sealed class GoogleBooksVolumes
{
    #region Properties

    /// <summary>
    /// Books found, or <see langword="null"/> if there are none
    /// </summary>
    public IReadOnlyList<GoogleBooksVolume?>? Items { get; init; }

    #endregion // Properties
}