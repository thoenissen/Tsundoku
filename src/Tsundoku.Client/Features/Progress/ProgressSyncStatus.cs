namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Outcome of the manual synchronization of the reading progress
/// </summary>
public enum ProgressSyncStatus
{
    /// <summary>
    /// The progress was synchronized and loaded into the collection
    /// </summary>
    Synchronized,

    /// <summary>
    /// The progress was synchronized, but could not be loaded into the collection
    /// </summary>
    NotLoaded,

    /// <summary>
    /// No account is linked, or the link has expired
    /// </summary>
    NotLinked,

    /// <summary>
    /// The last synchronization was too recent
    /// </summary>
    TooRecent,

    /// <summary>
    /// AniList limits the number of requests
    /// </summary>
    RateLimited,

    /// <summary>
    /// AniList did not provide the progress for another reason
    /// </summary>
    AniListFailed,

    /// <summary>
    /// The server cannot be reached or returned an unexpected response
    /// </summary>
    Failed
}