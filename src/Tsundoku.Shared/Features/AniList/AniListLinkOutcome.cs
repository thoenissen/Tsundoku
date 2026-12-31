namespace Tsundoku.Shared.Features.AniList;

/// <summary>
/// Outcome of linking an AniList account, which the server passes to the settings page after the user has returned from AniList
/// </summary>
public enum AniListLinkOutcome
{
    /// <summary>
    /// The account is linked
    /// </summary>
    Linked,

    /// <summary>
    /// The user denied the access at AniList
    /// </summary>
    Denied,

    /// <summary>
    /// The return does not belong to a link this browser has started, or it was started too long ago
    /// </summary>
    InvalidState,

    /// <summary>
    /// AniList did not provide the token or the account
    /// </summary>
    Failed
}