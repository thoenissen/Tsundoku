namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// State of an unresolved scan as the app knows it
/// </summary>
/// <remarks>
/// The names are also the ends of the resource keys with the texts of the states.
/// </remarks>
public enum UnresolvedScanState
{
    /// <summary>
    /// The scan is being sent to the server
    /// </summary>
    Sending,

    /// <summary>
    /// The server has stored the scan
    /// </summary>
    Stored,

    /// <summary>
    /// The server did not answer yet, so the scan is only stored on this device and is sent again automatically
    /// </summary>
    NotSent,

    /// <summary>
    /// The server rejected the scan, so it only exists in this app
    /// </summary>
    NotStored,

    /// <summary>
    /// The ISBN is being assigned to a volume
    /// </summary>
    Assigning,

    /// <summary>
    /// The server did not answer the assignment yet, which is sent again automatically. The volume is received after the answer.
    /// </summary>
    AssignmentWaiting
}