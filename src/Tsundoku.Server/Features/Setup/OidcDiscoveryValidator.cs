using System.Text.Json;

using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Features.Setup;

/// <summary>
/// Validates an authority by fetching its OpenID Connect discovery document
/// </summary>
public sealed class OidcDiscoveryValidator
{
    #region Constants

    /// <summary>
    /// Path of the discovery document relative to the authority
    /// </summary>
    public const string DiscoveryPath = "/.well-known/openid-configuration";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client fetching the discovery document
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Logger of the validator
    /// </summary>
    private readonly ILogger<OidcDiscoveryValidator> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OidcDiscoveryValidator"/> class
    /// </summary>
    /// <param name="client">Client fetching the discovery document</param>
    /// <param name="logger">Logger of the validator</param>
    public OidcDiscoveryValidator(HttpClient client, ILogger<OidcDiscoveryValidator> logger)
    {
        _client = client;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Fetches and checks the discovery document of an authority
    /// </summary>
    /// <param name="authority">Normalized authority without a trailing slash</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="null"/> if the authority is valid; otherwise the error found</returns>
    public async Task<SetupError?> ValidateAsync(string authority, CancellationToken cancellationToken)
    {
        string content;

        try
        {
            using (var response = await _client.GetAsync(new Uri(authority + DiscoveryPath), cancellationToken))
            {
                if (response.IsSuccessStatusCode == false)
                {
                    _logger.LogWarning("The discovery document of {Authority} returned status code {StatusCode}.", authority, (int)response.StatusCode);

                    return SetupError.InvalidDiscoveryDocument;
                }

                content = await response.Content.ReadAsStringAsync(cancellationToken);
            }
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "The discovery document of {Authority} cannot be fetched.", authority);

            return SetupError.AuthorityUnreachable;
        }
        catch (TaskCanceledException exception) when (cancellationToken.IsCancellationRequested == false)
        {
            _logger.LogWarning(exception, "Fetching the discovery document of {Authority} timed out.", authority);

            return SetupError.AuthorityUnreachable;
        }

        return CheckDocument(authority, content);
    }

    /// <summary>
    /// Checks the content of a discovery document
    /// </summary>
    /// <param name="authority">Normalized authority without a trailing slash</param>
    /// <param name="content">Content of the discovery document</param>
    /// <returns><see langword="null"/> if the document is valid; otherwise the error found</returns>
    private static SetupError? CheckDocument(string authority, string content)
    {
        try
        {
            using (var document = JsonDocument.Parse(content))
            {
                var root = document.RootElement;

                if (root.ValueKind != JsonValueKind.Object
                    || TryGetString(root, "issuer", out var issuer) == false
                    || TryGetString(root, "authorization_endpoint", out _) == false
                    || TryGetString(root, "token_endpoint", out _) == false
                    || TryGetString(root, "jwks_uri", out _) == false)
                {
                    return SetupError.InvalidDiscoveryDocument;
                }

                return string.Equals(issuer.TrimEnd('/'), authority, StringComparison.Ordinal)
                           ? null
                           : SetupError.IssuerMismatch;
            }
        }
        catch (JsonException)
        {
            return SetupError.InvalidDiscoveryDocument;
        }
    }

    /// <summary>
    /// Gets a non-empty string property of a JSON object
    /// </summary>
    /// <param name="element">JSON object</param>
    /// <param name="name">Name of the property</param>
    /// <param name="value">Value of the property</param>
    /// <returns><see langword="true"/> if the property exists and contains a non-empty string</returns>
    private static bool TryGetString(JsonElement element, string name, out string value)
    {
        value = string.Empty;

        if (element.TryGetProperty(name, out var property) == false
            || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;

        return value.Length > 0;
    }

    #endregion // Methods
}