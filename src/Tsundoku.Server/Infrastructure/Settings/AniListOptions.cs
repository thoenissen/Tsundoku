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

    #endregion // Properties
}