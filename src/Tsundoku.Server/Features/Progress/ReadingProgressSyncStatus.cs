namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Outcome of synchronizing the reading progress of a user
/// </summary>
public enum ReadingProgressSyncStatus
{
    /// <summary>
    /// The stored progress matches the AniList list
    /// </summary>
    Synchronized,

    /// <summary>
    /// The user does not exist
    /// </summary>
    UserNotFound,

    /// <summary>
    /// No account is linked, the link has expired, or the account was unlinked or replaced during the synchronization
    /// </summary>
    NotLinked,

    /// <summary>
    /// The user has to wait before the next manual synchronization
    /// </summary>
    Throttled
}