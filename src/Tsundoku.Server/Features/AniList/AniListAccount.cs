namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Account on AniList
/// </summary>
public sealed class AniListAccount
{
    #region Properties

    /// <summary>
    /// Identifier of the account
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Name of the account
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Address of the avatar as returned by AniList, or <see langword="null"/> if there is none
    /// </summary>
    public string? AvatarUrl { get; init; }

    #endregion // Properties
}