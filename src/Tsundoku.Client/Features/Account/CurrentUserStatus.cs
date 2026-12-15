namespace Tsundoku.Client.Features.Account;

/// <summary>
/// Outcome of loading the signed-in user
/// </summary>
public enum CurrentUserStatus
{
    /// <summary>
    /// The user is signed in
    /// </summary>
    Authenticated,

    /// <summary>
    /// The user is not signed in
    /// </summary>
    Unauthenticated,

    /// <summary>
    /// The server is in setup mode
    /// </summary>
    SetupRequired,

    /// <summary>
    /// The server cannot be reached or returned an unexpected response
    /// </summary>
    Unavailable
}