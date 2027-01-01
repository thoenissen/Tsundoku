namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Outcome of a scan in the mode <see cref="ScanMode.Receive"/>
/// </summary>
/// <remarks>
/// The names are also the names of the signals in <c>scan-feedback.js</c>.
/// </remarks>
public enum ReceiveOutcome
{
    /// <summary>
    /// The volume has been marked as received
    /// </summary>
    Received,

    /// <summary>
    /// The volume was already received, so nothing was changed
    /// </summary>
    AlreadyReceived,

    /// <summary>
    /// No volume has the ISBN, so nothing was changed
    /// </summary>
    UnknownIsbn,

    /// <summary>
    /// The receipt was not saved or not confirmed; only signalled after the answer, never the outcome at the scan
    /// </summary>
    Failed
}