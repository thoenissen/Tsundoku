namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Configuration keys of the system settings
/// </summary>
public static class SystemSettingKeys
{
    #region Constants

    /// <summary>
    /// Key of <see cref="OidcOptions.Authority"/>
    /// </summary>
    public const string OidcAuthority = OidcOptions.SectionName + ":" + nameof(OidcOptions.Authority);

    /// <summary>
    /// Key of <see cref="OidcOptions.ClientId"/>
    /// </summary>
    public const string OidcClientId = OidcOptions.SectionName + ":" + nameof(OidcOptions.ClientId);

    /// <summary>
    /// Key of <see cref="OidcOptions.ClientSecret"/> (secret)
    /// </summary>
    public const string OidcClientSecret = OidcOptions.SectionName + ":" + nameof(OidcOptions.ClientSecret);

    /// <summary>
    /// Key of <see cref="GeneralOptions.PublicBaseUrl"/>
    /// </summary>
    public const string GeneralPublicBaseUrl = GeneralOptions.SectionName + ":" + nameof(GeneralOptions.PublicBaseUrl);

    /// <summary>
    /// Key of <see cref="GeneralOptions.TimeZone"/>
    /// </summary>
    public const string GeneralTimeZone = GeneralOptions.SectionName + ":" + nameof(GeneralOptions.TimeZone);

    /// <summary>
    /// Key of <see cref="AniListOptions.ClientId"/>
    /// </summary>
    public const string AniListClientId = AniListOptions.SectionName + ":" + nameof(AniListOptions.ClientId);

    /// <summary>
    /// Key of <see cref="AniListOptions.ClientSecret"/> (secret)
    /// </summary>
    public const string AniListClientSecret = AniListOptions.SectionName + ":" + nameof(AniListOptions.ClientSecret);

    /// <summary>
    /// Key of <see cref="MetadataOptions.GoogleBooksApiKey"/> (secret)
    /// </summary>
    public const string MetadataGoogleBooksApiKey = MetadataOptions.SectionName + ":" + nameof(MetadataOptions.GoogleBooksApiKey);

    #endregion // Constants
}