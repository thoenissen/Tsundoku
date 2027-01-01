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
    /// The server did not answer, so the scan only exists in this app and is lost if it is reloaded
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
    /// The server did not answer the assignment, so it may or may not have been saved
    /// </summary>
    Unconfirmed
}