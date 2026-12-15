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

    #endregion // Properties
}