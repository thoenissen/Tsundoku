namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Steps of the setup wizard
/// </summary>
public enum SetupStep
{
    /// <summary>
    /// The state of the setup is loaded
    /// </summary>
    Loading,

    /// <summary>
    /// The setup is not available, because it has already been completed
    /// </summary>
    Unavailable,

    /// <summary>
    /// The setup token is entered
    /// </summary>
    Token,

    /// <summary>
    /// The settings are entered
    /// </summary>
    Settings,

    /// <summary>
    /// The settings are stored and the user is redirected to the sign-in
    /// </summary>
    Completed
}