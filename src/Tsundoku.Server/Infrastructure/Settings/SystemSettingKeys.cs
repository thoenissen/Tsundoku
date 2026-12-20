using System.Collections.Frozen;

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

    #region Fields

    /// <summary>
    /// All known keys in their canonical casing, looked up case-insensitively
    /// </summary>
    private static readonly FrozenDictionary<string, string> _knownKeys = new[]
                                                                          {
                                                                              OidcAuthority,
                                                                              OidcClientId,
                                                                              OidcClientSecret,
                                                                              GeneralPublicBaseUrl,
                                                                              GeneralTimeZone,
                                                                              AniListClientId,
                                                                              AniListClientSecret,
                                                                              MetadataGoogleBooksApiKey
                                                                          }.ToFrozenDictionary(key => key, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Keys whose values are always stored encrypted, looked up case-insensitively
    /// </summary>
    private static readonly FrozenSet<string> _secretKeys = new[]
                                                            {
                                                                OidcClientSecret,
                                                                AniListClientSecret,
                                                                MetadataGoogleBooksApiKey
                                                            }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    #endregion // Fields

    #region Properties

    /// <summary>
    /// All known keys in their canonical casing
    /// </summary>
    public static IReadOnlyCollection<string> All => _knownKeys.Values;

    /// <summary>
    /// Keys whose values are secrets and therefore always stored encrypted
    /// </summary>
    public static IReadOnlyCollection<string> Secrets => _secretKeys;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the canonical casing of a key
    /// </summary>
    /// <param name="key">Configuration key</param>
    /// <returns>The known key matching <paramref name="key"/> case-insensitively, or <paramref name="key"/> itself if it is not a known key</returns>
    public static string Normalize(string key)
    {
        return _knownKeys.GetValueOrDefault(key, key);
    }

    /// <summary>
    /// Determines whether a key belongs to a secret setting
    /// </summary>
    /// <param name="key">Configuration key, compared case-insensitively</param>
    /// <returns><see langword="true"/> if the value of the setting is always stored encrypted</returns>
    public static bool IsSecret(string key)
    {
        return _secretKeys.Contains(key);
    }

    #endregion // Methods
}