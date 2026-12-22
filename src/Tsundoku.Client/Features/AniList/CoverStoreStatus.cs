namespace Tsundoku.Client.Features.AniList;

/// <summary>
/// Outcome of storing the cover of a search result
/// </summary>
public enum CoverStoreStatus
{
    /// <summary>
    /// The cover is stored, so a command can refer to it
    /// </summary>
    Stored,

    /// <summary>
    /// The server cannot store the cover under the identifier, for example because AniList does not provide it
    /// </summary>
    Unavailable,

    /// <summary>
    /// The server cannot be reached or returned an unexpected response, so it is unknown whether the cover is stored
    /// </summary>
    Failed
}