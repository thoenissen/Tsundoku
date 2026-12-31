using System.Text.Json.Serialization;

namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Request that exchanges an authorization code for an access token
/// </summary>
internal sealed class AniListTokenRequest
{
    #region Properties

    /// <summary>
    /// Type of the grant
    /// </summary>
    [JsonPropertyName("grant_type")]
    public required string GrantType { get; init; }

    /// <summary>
    /// Client ID of the API client
    /// </summary>
    [JsonPropertyName("client_id")]
    public required string ClientId { get; init; }

    /// <summary>
    /// Client secret of the API client
    /// </summary>
    [JsonPropertyName("client_secret")]
    public required string ClientSecret { get; init; }

    /// <summary>
    /// Redirect URL the code was issued for
    /// </summary>
    [JsonPropertyName("redirect_uri")]
    public required string RedirectUrl { get; init; }

    /// <summary>
    /// Authorization code
    /// </summary>
    [JsonPropertyName("code")]
    public required string Code { get; init; }

    #endregion // Properties
}