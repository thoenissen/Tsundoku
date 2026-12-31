using System.Text.Json.Serialization;

namespace Tsundoku.Shared.Features.Settings;

/// <summary>
/// Reasons why the server rejects changed system settings
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SystemSettingsError>))]
public enum SystemSettingsError
{
    /// <summary>
    /// A client secret of AniList was entered without a client ID
    /// </summary>
    MissingAniListClientId,

    /// <summary>
    /// A client ID of AniList was entered, but no client secret is entered or stored
    /// </summary>
    MissingAniListClientSecret,

    /// <summary>
    /// The time zone is not part of the list offered by the server
    /// </summary>
    UnknownTimeZone
}