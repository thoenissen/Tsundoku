namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Steps of a change about which a page is informed
/// </summary>
public enum SubmissionOutcome
{
    /// <summary>
    /// The change has started, so the outcome of the previous one no longer matters
    /// </summary>
    Started,

    /// <summary>
    /// The change contains an invalid value, so nothing was sent
    /// </summary>
    Invalid,

    /// <summary>
    /// The server has not answered yet. The change is stored on the device and sent again automatically, so a page treats it as done.
    /// </summary>
    Waiting,

    /// <summary>
    /// The server has answered with one result per command
    /// </summary>
    Answered
}