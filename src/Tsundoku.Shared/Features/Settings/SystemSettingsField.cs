using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Settings;

/// <summary>
/// Settings that can be edited on the system settings page
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SystemSettingsField>))]
public enum SystemSettingsField
{
    /// <summary>
    /// Client ID of the AniList API client
    /// </summary>
    AniListClientId,

    /// <summary>
    /// Client secret of the AniList API client
    /// </summary>
    AniListClientSecret,

    /// <summary>
    /// API key of Google Books
    /// </summary>
    GoogleBooksApiKey,

    /// <summary>
    /// Time zone
    /// </summary>
    TimeZone
}