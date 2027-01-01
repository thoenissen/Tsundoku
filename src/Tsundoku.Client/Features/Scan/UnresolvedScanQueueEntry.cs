using Tsundoku.Shared.Features.Scan;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Everything the app knows about a scanned ISBN that is not part of the collection. Only the <see cref="UnresolvedScanQueue"/> changes it.
/// </summary>
public sealed class UnresolvedScanQueueEntry
{
    #region Properties

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Command that stores the scan, or <see langword="null"/> if there is nothing to store
    /// </summary>
    public CreateUnresolvedScanCommand? Command { get; set; }

    /// <summary>
    /// Whether <see cref="Command"/> is not answered yet
    /// </summary>
    public bool IsSending { get; set; }

    /// <summary>
    /// Whether the server rejected <see cref="Command"/>, so sending the same one again is useless
    /// </summary>
    public bool IsRejected { get; set; }

    /// <summary>
    /// Completes when the last request with <see cref="Command"/> is answered
    /// </summary>
    public Task Sending { get; set; } = Task.CompletedTask;

    /// <summary>
    /// Running or unanswered assignment, or <see langword="null"/> if there is none
    /// </summary>
    public UnresolvedScanAssignment? Assignment { get; set; }

    /// <summary>
    /// Reason why the last dismissal or assignment did not succeed
    /// </summary>
    public UnresolvedScanProblem Problem { get; set; }

    /// <summary>
    /// Whether the scan is waiting for a connection: not stored, not being sent and not rejected
    /// </summary>
    public bool IsWaiting => Command != null
                             && IsSending == false
                             && IsRejected == false
                             && Assignment?.IsRunning != true;

    #endregion // Properties
}