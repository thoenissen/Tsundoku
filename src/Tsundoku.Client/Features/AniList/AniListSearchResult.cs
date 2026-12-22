using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Client.Features.AniList;

/// <summary>
/// Result of a search on AniList
/// </summary>
public sealed class AniListSearchResult
{
    #region Properties

    /// <summary>
    /// Outcome of the search
    /// </summary>
    public required AniListSearchStatus Status { get; init; }

    /// <summary>
    /// Matches, which are empty unless <see cref="Status"/> is <see cref="AniListSearchStatus.Succeeded"/>
    /// </summary>
    public IReadOnlyList<AniListMediaResponse> Media { get; init; } = [];

    #endregion // Properties
}