namespace Tsundoku.Shared.Features.Settings;

/// <summary>
/// System settings that are currently in effect
/// </summary>
/// <remarks>
/// Secrets are never returned; the response only tells whether they exist.
/// </remarks>
public sealed class SystemSettingsResponse
{
    #region Properties

    /// <summary>
    /// Redirect URL to register for the API client at AniList
    /// </summary>
    public required string AniListRedirectUrl { get; init; }

    /// <summary>
    /// Client ID of the AniList API client, or <see langword="null"/> if none is configured
    /// </summary>
    public string? AniListClientId { get; init; }

    /// <summary>
    /// Whether a client secret of the AniList API client exists
    /// </summary>
    public required bool HasAniListClientSecret { get; init; }

    /// <summary>
    /// Whether an API key of Google Books exists
    /// </summary>
    public required bool HasGoogleBooksApiKey { get; init; }

    /// <summary>
    /// IANA identifier of the time zone
    /// </summary>
    public required string TimeZone { get; init; }

    /// <summary>
    /// IANA identifiers of the time zones that can be selected
    /// </summary>
    public required IReadOnlyList<string> TimeZones { get; init; }

    /// <summary>
    /// Settings fixed by the server configuration, which cannot be changed in the application
    /// </summary>
    public required IReadOnlyList<SystemSettingsField> OverriddenSettings { get; init; }

    #endregion // Properties
}