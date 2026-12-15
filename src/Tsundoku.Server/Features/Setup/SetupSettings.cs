namespace Tsundoku.Server.Features.Setup;

/// <summary>
/// Validated and normalized settings of the first-run setup
/// </summary>
public sealed class SetupSettings
{
    #region Properties

    /// <summary>
    /// Public base URL of the application without a trailing slash
    /// </summary>
    public required string PublicBaseUrl { get; init; }

    /// <summary>
    /// Authority of the OpenID Connect provider without a trailing slash
    /// </summary>
    public required string Authority { get; init; }

    /// <summary>
    /// Client ID of the application
    /// </summary>
    public required string ClientId { get; init; }

    /// <summary>
    /// Client secret of the confidential client
    /// </summary>
    public required string ClientSecret { get; init; }

    #endregion // Properties
}