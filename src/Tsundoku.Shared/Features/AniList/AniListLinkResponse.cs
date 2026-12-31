namespace Tsundoku.Shared.Features.AniList;

/// <summary>
/// AniList link of the signed-in user
/// </summary>
/// <remarks>
/// The access token is never returned.
/// </remarks>
public sealed class AniListLinkResponse
{
    #region Properties

    /// <summary>
    /// Whether an AniList API client is configured, without which no account can be linked
    /// </summary>
    public required bool IsConfigured { get; init; }

    /// <summary>
    /// Linked account, or <see langword="null"/> if none is linked
    /// </summary>
    public AniListLinkedAccountResponse? Account { get; init; }

    #endregion // Properties
}