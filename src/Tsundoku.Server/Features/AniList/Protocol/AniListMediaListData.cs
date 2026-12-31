namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Result of the query for the manga list of an account
/// </summary>
internal sealed class AniListMediaListData
{
    #region Properties

    /// <summary>
    /// Chunk of the manga list
    /// </summary>
    public AniListMediaListCollection? MediaListCollection { get; init; }

    #endregion // Properties
}