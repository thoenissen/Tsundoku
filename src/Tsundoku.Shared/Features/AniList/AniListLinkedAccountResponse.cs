namespace Tsundoku.Shared.Features.AniList;

/// <summary>
/// AniList account linked to a user
/// </summary>
public sealed class AniListLinkedAccountResponse
{
    #region Properties

    /// <summary>
    /// Name of the account at the time of linking
    /// </summary>
    public required string UserName { get; init; }

    /// <summary>
    /// Identifier of the stored avatar, or <see langword="null"/> if there is none
    /// </summary>
    public Guid? AvatarImageId { get; init; }

    /// <summary>
    /// Time at which the link expires
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }

    #endregion // Properties
}