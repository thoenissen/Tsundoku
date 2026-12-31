namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Result of synchronizing the reading progress of a user
/// </summary>
public sealed class ReadingProgressSyncResult
{
    #region Properties

    /// <summary>
    /// Outcome
    /// </summary>
    public required ReadingProgressSyncStatus Status { get; init; }

    /// <summary>
    /// Time to wait if the outcome is <see cref="ReadingProgressSyncStatus.Throttled"/>; otherwise <see langword="null"/>
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    #endregion // Properties
}