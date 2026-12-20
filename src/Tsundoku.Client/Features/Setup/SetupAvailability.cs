namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Outcome of loading the state of the setup
/// </summary>
public enum SetupAvailability
{
    /// <summary>
    /// The server is in setup mode and the wizard can be used
    /// </summary>
    Available,

    /// <summary>
    /// The setup has already been completed
    /// </summary>
    AlreadyCompleted,

    /// <summary>
    /// The server cannot be reached or returned an unexpected response
    /// </summary>
    Failed
}