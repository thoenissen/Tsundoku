namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Status list or custom list of an account
/// </summary>
internal sealed class AniListMediaListGroup
{
    #region Properties

    /// <summary>
    /// Entries of the list
    /// </summary>
    public IReadOnlyList<AniListMediaListEntry?>? Entries { get; init; }

    #endregion // Properties
}