namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Result of the viewer query
/// </summary>
internal sealed class AniListViewerData
{
    #region Properties

    /// <summary>
    /// Account the access token belongs to
    /// </summary>
    public AniListViewer? Viewer { get; init; }

    #endregion // Properties
}