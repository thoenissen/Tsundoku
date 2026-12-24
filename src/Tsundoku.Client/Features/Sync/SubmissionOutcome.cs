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
    /// The server did not answer the commands, so it is unknown which of them it has applied
    /// </summary>
    Unanswered,

    /// <summary>
    /// The server has answered with one result per command
    /// </summary>
    Answered
}