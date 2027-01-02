using Tsundoku.Shared.Features.Scan;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Everything the app knows about a scanned ISBN that is not part of the collection. Only the <see cref="UnresolvedScanTracker"/> changes it.
/// </summary>
public sealed class UnresolvedScanTrackerEntry
{
    #region Properties

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    public required string Isbn { get; init; }

    /// <summary>
    /// Command that should have stored the scan but was rejected, or <see langword="null"/> if there is none
    /// </summary>
    public CreateUnresolvedScanCommand? RejectedCommand { get; set; }

    /// <summary>
    /// Assignment that is running or waits for the answer of the server, or <see langword="null"/> if there is none
    /// </summary>
    public UnresolvedScanAssignment? Assignment { get; set; }

    /// <summary>
    /// Reason why the last dismissal, resolution or assignment did not succeed
    /// </summary>
    public UnresolvedScanProblem Problem { get; set; }

    #endregion // Properties
}