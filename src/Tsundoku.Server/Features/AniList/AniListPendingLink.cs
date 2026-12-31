namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Link a user has started and not finished yet
/// </summary>
public sealed class AniListPendingLink
{
    #region Properties

    /// <summary>
    /// Random value AniList returns, which proves that the return belongs to this link
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    /// Identifier of the user who started the link
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Redirect URL sent to AniList, which has to be repeated when the code is redeemed
    /// </summary>
    public required string RedirectUrl { get; init; }

    /// <summary>
    /// Time from which the link can no longer be finished
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }

    #endregion // Properties
}