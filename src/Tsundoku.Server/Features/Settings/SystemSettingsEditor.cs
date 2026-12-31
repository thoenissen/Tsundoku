using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Api;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Server.Features.Settings;

/// <summary>
/// Reads and changes the settings of the system settings page
/// </summary>
public sealed class SystemSettingsEditor
{
    #region Fields

    /// <summary>
    /// Configuration keys of the settings that can be edited
    /// </summary>
    private static readonly IReadOnlyList<KeyValuePair<SystemSettingsField, string>> _keys = [
                                                                                                 new(SystemSettingsField.AniListClientId, SystemSettingKeys.AniListClientId),
                                                                                                 new(SystemSettingsField.AniListClientSecret, SystemSettingKeys.AniListClientSecret),
                                                                                                 new(SystemSettingsField.GoogleBooksApiKey, SystemSettingKeys.MetadataGoogleBooksApiKey),
                                                                                                 new(SystemSettingsField.TimeZone, SystemSettingKeys.GeneralTimeZone)
                                                                                             ];

    /// <summary>
    /// Stores the settings
    /// </summary>
    private readonly SystemSettingsService _service;

    /// <summary>
    /// Knows which settings are fixed by the server configuration
    /// </summary>
    private readonly SystemSettingOverrides _overrides;

    /// <summary>
    /// General settings
    /// </summary>
    private readonly IOptionsMonitor<GeneralOptions> _generalOptions;

    /// <summary>
    /// Settings of the AniList API client
    /// </summary>
    private readonly IOptionsMonitor<AniListOptions> _aniListOptions;

    /// <summary>
    /// Settings of the metadata providers
    /// </summary>
    private readonly IOptionsMonitor<MetadataOptions> _metadataOptions;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemSettingsEditor"/> class
    /// </summary>
    /// <param name="service">Stores the settings</param>
    /// <param name="overrides">Knows which settings are fixed by the server configuration</param>
    /// <param name="generalOptions">General settings</param>
    /// <param name="aniListOptions">Settings of the AniList API client</param>
    /// <param name="metadataOptions">Settings of the metadata providers</param>
    public SystemSettingsEditor(SystemSettingsService service,
                                SystemSettingOverrides overrides,
                                IOptionsMonitor<GeneralOptions> generalOptions,
                                IOptionsMonitor<AniListOptions> aniListOptions,
                                IOptionsMonitor<MetadataOptions> metadataOptions)
    {
        _service = service;
        _overrides = overrides;
        _generalOptions = generalOptions;
        _aniListOptions = aniListOptions;
        _metadataOptions = metadataOptions;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the settings that are currently in effect
    /// </summary>
    /// <param name="request">Current request, which provides the origin of the redirect URL if no public base URL is configured</param>
    /// <returns>The settings without the secrets</returns>
    public SystemSettingsResponse GetSettings(HttpRequest request)
    {
        var general = _generalOptions.CurrentValue;
        var aniList = _aniListOptions.CurrentValue;

        if (general.TryGetPublicOrigin(out var origin) == false)
        {
            origin = $"{request.Scheme}://{request.Host}{request.PathBase}";
        }

        return new SystemSettingsResponse
               {
                   AniListRedirectUrl = origin + ApiPaths.AniListCallback,
                   AniListClientId = aniList.ClientId,
                   HasAniListClientSecret = string.IsNullOrWhiteSpace(aniList.ClientSecret) == false,
                   HasGoogleBooksApiKey = string.IsNullOrWhiteSpace(_metadataOptions.CurrentValue.GoogleBooksApiKey) == false,
                   TimeZone = general.TimeZone,
                   TimeZones = TimeZoneCatalog.GetIds(general.TimeZone),
                   OverriddenSettings = _keys.Where(entry => _overrides.IsOverridden(entry.Value))
                                             .Select(entry => entry.Key)
                                             .ToList()
               };
    }

    /// <summary>
    /// Validates and stores edited settings, which take effect at once
    /// </summary>
    /// <param name="request">Current request</param>
    /// <param name="settings">Edited settings</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="null"/> if the settings are valid; otherwise the reason of the rejection, in which case nothing is stored</returns>
    public async Task<SystemSettingsError?> UpdateAsync(HttpRequest request, UpdateSystemSettingsRequest settings, CancellationToken cancellationToken)
    {
        var error = SystemSettingsChangeBuilder.Build(settings, GetSettings(request), out var changes);

        if (error == null && changes.Count > 0)
        {
            await _service.SetAsync(changes, cancellationToken);
        }

        return error;
    }

    #endregion // Methods
}