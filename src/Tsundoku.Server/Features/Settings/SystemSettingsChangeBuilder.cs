using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Server.Features.Settings;

/// <summary>
/// Validates edited system settings and determines the changes to store
/// </summary>
/// <remarks>
/// Values that were not edited or do not differ from the current ones are not stored. A value for a setting fixed by the
/// server configuration is treated as if it had not been sent, so it neither becomes a change nor causes an error.
/// </remarks>
public static class SystemSettingsChangeBuilder
{
    #region Methods

    /// <summary>
    /// Validates the edited settings
    /// </summary>
    /// <param name="request">Edited settings</param>
    /// <param name="current">Settings that are currently in effect</param>
    /// <param name="changes">Changes to store; empty if the settings are rejected</param>
    /// <returns><see langword="null"/> if the settings are valid; otherwise the first error found</returns>
    public static SystemSettingsError? Build(UpdateSystemSettingsRequest request, SystemSettingsResponse current, out IReadOnlyList<SystemSettingChange> changes)
    {
        var result = new List<SystemSettingChange>();
        var error = AddAniListChanges(request, current, result)
                        ?? AddTimeZoneChange(request, current, result);

        if (error == null)
        {
            AddGoogleBooksChange(request, current, result);

            changes = result;
        }
        else
        {
            changes = [];
        }

        return error;
    }

    /// <summary>
    /// Adds the changes of the AniList API client
    /// </summary>
    /// <param name="request">Edited settings</param>
    /// <param name="current">Settings that are currently in effect</param>
    /// <param name="changes">Changes to store</param>
    /// <returns><see langword="null"/> if the values are valid; otherwise the error found</returns>
    private static SystemSettingsError? AddAniListChanges(UpdateSystemSettingsRequest request, SystemSettingsResponse current, List<SystemSettingChange> changes)
    {
        var isIdOverridden = IsOverridden(current, SystemSettingsField.AniListClientId);
        var isSecretOverridden = IsOverridden(current, SystemSettingsField.AniListClientSecret);
        var currentId = current.AniListClientId?.Trim() ?? string.Empty;
        var id = isIdOverridden ? null : request.AniListClientId?.Trim();
        var secret = isSecretOverridden ? null : GetSecret(request.AniListClientSecret);

        if (secret != null && isIdOverridden == false && string.IsNullOrEmpty(id ?? currentId))
        {
            return SystemSettingsError.MissingAniListClientId;
        }

        if (id != null && id != currentId)
        {
            if (id.Length > 0 && secret == null && isSecretOverridden == false && current.HasAniListClientSecret == false)
            {
                return SystemSettingsError.MissingAniListClientSecret;
            }

            changes.Add(CreateChange(SystemSettingKeys.AniListClientId, id.Length == 0 ? null : id));
        }

        if (secret != null)
        {
            changes.Add(CreateChange(SystemSettingKeys.AniListClientSecret, secret));
        }
        else if (id is { Length: 0 } && isSecretOverridden == false)
        {
            // A stored secret that cannot be decrypted is reported as missing, but has to disappear as well.
            changes.Add(CreateChange(SystemSettingKeys.AniListClientSecret, null));
        }

        return null;
    }

    /// <summary>
    /// Adds the change of the time zone
    /// </summary>
    /// <param name="request">Edited settings</param>
    /// <param name="current">Settings that are currently in effect</param>
    /// <param name="changes">Changes to store</param>
    /// <returns><see langword="null"/> if the time zone is valid; otherwise the error found</returns>
    private static SystemSettingsError? AddTimeZoneChange(UpdateSystemSettingsRequest request, SystemSettingsResponse current, List<SystemSettingChange> changes)
    {
        var timeZone = request.TimeZone?.Trim();

        if (timeZone == null
            || timeZone == current.TimeZone
            || IsOverridden(current, SystemSettingsField.TimeZone))
        {
            return null;
        }

        // Looking up the time zone is not enough, because the lookup also accepts Windows identifiers and another casing.
        if (current.TimeZones.Contains(timeZone, StringComparer.Ordinal) == false)
        {
            return SystemSettingsError.UnknownTimeZone;
        }

        changes.Add(CreateChange(SystemSettingKeys.GeneralTimeZone, timeZone));

        return null;
    }

    /// <summary>
    /// Adds the change of the API key of Google Books
    /// </summary>
    /// <param name="request">Edited settings</param>
    /// <param name="current">Settings that are currently in effect</param>
    /// <param name="changes">Changes to store</param>
    private static void AddGoogleBooksChange(UpdateSystemSettingsRequest request, SystemSettingsResponse current, List<SystemSettingChange> changes)
    {
        var apiKey = GetSecret(request.GoogleBooksApiKey);

        if (IsOverridden(current, SystemSettingsField.GoogleBooksApiKey)
            || (apiKey == null && request.RemoveGoogleBooksApiKey == false))
        {
            return;
        }

        changes.Add(CreateChange(SystemSettingKeys.MetadataGoogleBooksApiKey, apiKey));
    }

    /// <summary>
    /// Checks whether a setting is fixed by the server configuration
    /// </summary>
    /// <param name="current">Settings that are currently in effect</param>
    /// <param name="field">Setting</param>
    /// <returns><see langword="true"/> if the setting cannot be changed</returns>
    private static bool IsOverridden(SystemSettingsResponse current, SystemSettingsField field)
    {
        return current.OverriddenSettings.Contains(field);
    }

    /// <summary>
    /// Gets an entered secret
    /// </summary>
    /// <param name="value">Value of the request</param>
    /// <returns>The trimmed secret, or <see langword="null"/> if none was entered</returns>
    private static string? GetSecret(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
                   ? null
                   : value.Trim();
    }

    /// <summary>
    /// Creates a change
    /// </summary>
    /// <param name="key">Configuration key of the setting</param>
    /// <param name="value">New value, or <see langword="null"/> to remove the setting</param>
    /// <returns>The change</returns>
    private static SystemSettingChange CreateChange(string key, string? value)
    {
        return new SystemSettingChange
               {
                   Key = key,
                   Value = value,
                   IsSecret = SystemSettingKeys.IsSecret(key)
               };
    }

    #endregion // Methods
}