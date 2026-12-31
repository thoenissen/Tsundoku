namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Settings of the AniList API client
/// </summary>
public sealed class AniListOptions
{
    #region Constants

    /// <summary>
    /// Configuration section of the options
    /// </summary>
    public const string SectionName = "AniList";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Client ID of the AniList API client
    /// </summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// Client secret of the AniList API client
    /// </summary>
    public string? ClientSecret { get; set; }

    /// <summary>
    /// Whether the client ID and the client secret are set, without which no account can be linked
    /// </summary>
    public bool IsConfigured => string.IsNullOrWhiteSpace(ClientId) == false
                                && string.IsNullOrWhiteSpace(ClientSecret) == false;

    #endregion // Properties
}