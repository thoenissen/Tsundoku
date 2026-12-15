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

    /// <summary>
    /// Whether the authority has to use HTTPS
    /// </summary>
    /// <remarks>
    /// This value is not stored by the setup wizard. It can only be disabled through the standard configuration, for example
    /// for development or tests against a provider without TLS.
    /// </remarks>
    public bool RequireHttpsMetadata { get; set; } = true;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether all settings required to sign in are present
    /// </summary>
    /// <returns><see langword="true"/> if the authority, the client ID and the client secret are configured</returns>
    public bool IsConfigured()
    {
        return string.IsNullOrWhiteSpace(Authority) == false
               && string.IsNullOrWhiteSpace(ClientId) == false
               && string.IsNullOrWhiteSpace(ClientSecret) == false;
    }

    #endregion // Methods
}