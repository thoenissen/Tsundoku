namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Result of the manual synchronization of the reading progress
/// </summary>
public sealed class ProgressSyncResult
{
    #region Properties

    /// <summary>
    /// Outcome of the synchronization
    /// </summary>
    public required ProgressSyncStatus Status { get; init; }

    /// <summary>
    /// Time after which the synchronization can be repeated if <see cref="Status"/> is <see cref="ProgressSyncStatus.TooRecent"/> or <see cref="ProgressSyncStatus.RateLimited"/>
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    #endregion // Properties
}