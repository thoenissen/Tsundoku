namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Linked AniList account whose list is requested
/// </summary>
internal sealed class ReadingProgressSyncAccount
{
    #region Properties

    /// <summary>
    /// Identifier of the account on AniList
    /// </summary>
    public required int AniListUserId { get; init; }

    /// <summary>
    /// Access token of the account
    /// </summary>
    public required string Token { get; init; }

    /// <summary>
    /// Stored access token, which identifies the link the account was read from
    /// </summary>
    public required string EncryptedToken { get; init; }

    #endregion // Properties
}