namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Settings of the OpenID Connect provider (Keycloak)
/// </summary>
public sealed class OidcOptions
{
    #region Constants

    /// <summary>
    /// Configuration section of the options
    /// </summary>
    public const string SectionName = "Oidc";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Authority (issuer URL) of the provider, for example <c>https://auth.example.com/realms/tsundoku</c>
    /// </summary>
    public string? Authority { get; set; }

    /// <summary>
    /// Client ID of the application
    /// </summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// Client secret of the confidential client
    /// </summary>
    public string? ClientSecret { get; set; }

    #endregion // Properties
}