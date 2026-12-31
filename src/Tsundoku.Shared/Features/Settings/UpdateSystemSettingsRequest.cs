namespace Tsundoku.Shared.Features.Settings;

/// <summary>
/// Edited system settings
/// </summary>
/// <remarks>
/// Only edited values are sent, so that settings changed on another device in the meantime are kept.
/// </remarks>
public sealed class UpdateSystemSettingsRequest
{
    #region Properties

    /// <summary>
    /// Client ID of the AniList API client; <see langword="null"/> keeps the current one, an empty value removes the client ID and the client secret
    /// </summary>
    public string? AniListClientId { get; set; }

    /// <summary>
    /// New client secret of the AniList API client; <see langword="null"/> or a blank value keeps the current one
    /// </summary>
    public string? AniListClientSecret { get; set; }

    /// <summary>
    /// New API key of Google Books; <see langword="null"/> or a blank value keeps the current one unless <see cref="RemoveGoogleBooksApiKey"/> is set
    /// </summary>
    public string? GoogleBooksApiKey { get; set; }

    /// <summary>
    /// Whether the API key of Google Books is removed; ignored if <see cref="GoogleBooksApiKey"/> contains a new one
    /// </summary>
    public bool RemoveGoogleBooksApiKey { get; set; }

    /// <summary>
    /// IANA identifier of the time zone; <see langword="null"/> keeps the current one
    /// </summary>
    public string? TimeZone { get; set; }

    #endregion // Properties
}