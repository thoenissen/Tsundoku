namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Claim types of the authentication cookie
/// </summary>
public static class TsundokuClaimTypes
{
    #region Constants

    /// <summary>
    /// Subject of the user at the OpenID Connect provider
    /// </summary>
    public const string Subject = "sub";

    /// <summary>
    /// Display name issued by the OpenID Connect provider
    /// </summary>
    public const string Name = "name";

    /// <summary>
    /// User name issued by the OpenID Connect provider
    /// </summary>
    public const string PreferredUserName = "preferred_username";

    /// <summary>
    /// Identifier of the <see cref="Data.Entities.AppUser"/>
    /// </summary>
    public const string UserId = "tsundoku_user_id";

    #endregion // Constants
}