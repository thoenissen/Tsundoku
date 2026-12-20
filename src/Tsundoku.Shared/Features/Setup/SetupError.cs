using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Setup;

/// <summary>
/// Reasons why the first-run setup rejects a request
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SetupError>))]
public enum SetupError
{
    /// <summary>
    /// The setup token is missing or wrong
    /// </summary>
    InvalidSetupToken,

    /// <summary>
    /// The public base URL is not an absolute HTTPS URL without a path
    /// </summary>
    InvalidPublicBaseUrl,

    /// <summary>
    /// The authority is not an absolute HTTPS URL
    /// </summary>
    InvalidAuthority,

    /// <summary>
    /// The client ID is missing
    /// </summary>
    MissingClientId,

    /// <summary>
    /// The client secret is missing
    /// </summary>
    MissingClientSecret,

    /// <summary>
    /// The discovery document of the authority cannot be fetched
    /// </summary>
    AuthorityUnreachable,

    /// <summary>
    /// The authority does not return a valid OpenID Connect discovery document
    /// </summary>
    InvalidDiscoveryDocument,

    /// <summary>
    /// The issuer in the discovery document differs from the authority
    /// </summary>
    IssuerMismatch,

    /// <summary>
    /// The setup has already been completed
    /// </summary>
    SetupCompleted
}