namespace Tsundoku.Data.Entities;

/// <summary>
/// User of the application, identified by the Keycloak subject
/// </summary>
public class AppUser : EntityBase
{
    #region Properties

    /// <summary>
    /// Subject (<c>sub</c> claim) of the user in Keycloak
    /// </summary>
    public required string KeycloakSubject { get; set; }

    /// <summary>
    /// Name displayed in the application
    /// </summary>
    public required string DisplayName { get; set; }

    /// <summary>
    /// Culture of the user interface (for example <c>en</c> or <c>de</c>)
    /// </summary>
    public required string Culture { get; set; }

    /// <summary>
    /// Identifier of the linked account on AniList, or <see langword="null"/> if none is linked
    /// </summary>
    /// <remarks>
    /// Several users may link the same account.
    /// </remarks>
    public int? AniListUserId { get; set; }

    /// <summary>
    /// Name of the linked account on AniList at the time of linking, or <see langword="null"/> if none is linked
    /// </summary>
    public string? AniListUserName { get; set; }

    /// <summary>
    /// Identifier of the <see cref="CoverImage"/> with the avatar of the linked account at the time of linking, or <see langword="null"/> if there is none
    /// </summary>
    public Guid? AniListAvatarImageId { get; set; }

    /// <summary>
    /// Access token of the linked account, encrypted with ASP.NET Core Data Protection, or <see langword="null"/> if no account is linked
    /// </summary>
    public string? AniListTokenEncrypted { get; set; }

    /// <summary>
    /// Time at which the access token expires, or <see langword="null"/> if no account is linked
    /// </summary>
    public DateTimeOffset? AniListTokenExpiresAt { get; set; }

    #endregion // Properties
}