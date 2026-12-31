namespace Tsundoku.Shared.Features.AniList;

/// <summary>
/// Started link of an AniList account
/// </summary>
public sealed class AniListLinkStartResponse
{
    #region Properties

    /// <summary>
    /// Address at AniList where the user grants the access
    /// </summary>
    public required string AuthorizationUrl { get; init; }

    #endregion // Properties
}