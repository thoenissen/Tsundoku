namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Result of the media details query
/// </summary>
internal sealed class AniListMediaData
{
    #region Properties

    /// <summary>
    /// Requested media
    /// </summary>
    public AniListMedia? Media { get; init; }

    #endregion // Properties
}