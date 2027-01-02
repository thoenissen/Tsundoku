namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Reason why the last change of a scanned receipt did not succeed
/// </summary>
public enum ScanReceiptProblem
{
    /// <summary>
    /// The change succeeded or is not answered yet
    /// </summary>
    None,

    /// <summary>
    /// The server rejected the change, because the volume was deleted
    /// </summary>
    NotSaved
}