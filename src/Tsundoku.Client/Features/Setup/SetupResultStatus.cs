namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Outcome of a setup request
/// </summary>
public enum SetupResultStatus
{
    /// <summary>
    /// The request succeeded
    /// </summary>
    Succeeded,

    /// <summary>
    /// The server rejected the request and reported the reason
    /// </summary>
    Rejected,

    /// <summary>
    /// The setup has already been completed, for example in another browser
    /// </summary>
    AlreadyCompleted,

    /// <summary>
    /// The server cannot be reached or returned an unexpected response
    /// </summary>
    Failed
}