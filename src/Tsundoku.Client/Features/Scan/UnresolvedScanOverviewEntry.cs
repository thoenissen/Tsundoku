namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Scanned ISBN that still has to be assigned or dismissed
/// </summary>
public sealed record UnresolvedScanOverviewEntry
{
    #region Properties

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Point in time of the last scan
    /// </summary>
    public required DateTimeOffset ScannedAt { get; init; }

    /// <summary>
    /// State of the scan
    /// </summary>
    public required UnresolvedScanState State { get; init; }

    /// <summary>
    /// Reason why the last dismissal or assignment did not succeed
    /// </summary>
    public required UnresolvedScanProblem Problem { get; init; }

    /// <summary>
    /// Whether the scan or its unanswered assignment can be sent again
    /// </summary>
    public bool CanRetry => State is UnresolvedScanState.NotSent or UnresolvedScanState.NotStored or UnresolvedScanState.Unconfirmed;

    /// <summary>
    /// Whether the ISBN can be assigned or the scan dismissed, which needs the answers to all earlier requests except the one that stores the scan
    /// </summary>
    public bool CanResolve => State is UnresolvedScanState.Stored or UnresolvedScanState.NotSent or UnresolvedScanState.NotStored;

    #endregion // Properties
}