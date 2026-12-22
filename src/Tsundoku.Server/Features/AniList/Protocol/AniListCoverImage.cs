namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// URLs of the cover image of a media
/// </summary>
internal sealed class AniListCoverImage
{
    #region Properties

    /// <summary>
    /// URL of the largest version
    /// </summary>
    public string? ExtraLarge { get; init; }

    /// <summary>
    /// URL of the large version
    /// </summary>
    public string? Large { get; init; }

    #endregion // Properties
}