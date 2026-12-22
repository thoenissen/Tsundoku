namespace Tsundoku.Client.Features.AniList;

/// <summary>
/// Outcome of a search on AniList
/// </summary>
public enum AniListSearchStatus
{
    /// <summary>
    /// The search succeeded, possibly without matches
    /// </summary>
    Succeeded,

    /// <summary>
    /// AniList currently limits the number of requests
    /// </summary>
    RateLimited,

    /// <summary>
    /// The server or AniList cannot be reached or returned an unexpected response
    /// </summary>
    Failed
}