namespace Tsundoku.Shared.Features.Setup;

/// <summary>
/// Settings entered in the first-run setup wizard
/// </summary>
public sealed class SetupRequest
{
    #region Properties

    /// <summary>
    /// Public base URL of the application, for example <c>https://app.example.com</c>
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    /// <summary>
    /// Authority (issuer URL) of the OpenID Connect provider, for example <c>https://auth.example.com/realms/tsundoku</c>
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