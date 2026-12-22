namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Page of a list
/// </summary>
internal sealed class AniListPage
{
    #region Properties

    /// <summary>
    /// Media on the page
    /// </summary>
    public IReadOnlyList<AniListMedia?>? Media { get; init; }

    #endregion // Properties
}