using System.Text.Json.Serialization;

namespace Tsundoku.Server.Features.AniList.Protocol;

/// <summary>
/// Response with an access token
/// </summary>
internal sealed class AniListTokenResponse
{
    #region Properties

    /// <summary>
    /// Access token
    /// </summary>
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; init; }

    /// <summary>
    /// Lifetime of the access token in seconds
    /// </summary>
    [JsonPropertyName("expires_in")]
    public int? ExpiresIn { get; init; }

    #endregion // Properties
}