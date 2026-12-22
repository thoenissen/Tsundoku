namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Result of the search query
/// </summary>
internal sealed class AniListSearchData
{
    #region Properties

    /// <summary>
    /// Page with the matches
    /// </summary>
    public AniListPage? Page { get; init; }

    #endregion // Properties
}