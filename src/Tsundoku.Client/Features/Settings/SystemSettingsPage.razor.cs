using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Client.Features.Settings;

/// <summary>
/// Settings of the whole application, which every signed-in user can change
/// </summary>
/// <remarks>
/// Only values the user edited are sent, so a page that has been open for a while does not undo a change made on another device.
/// </remarks>
public partial class SystemSettingsPage : IDisposable
{
    #region Fields

    /// <summary>
    /// Settings last returned by the server, or <see langword="null"/> as long as nothing is loaded
    /// </summary>
    private SystemSettingsResponse? _settings;

    /// <summary>
    /// Entered client ID of AniList
    /// </summary>
    private string? _aniListClientId;

    /// <summary>
    /// Entered client secret of AniList; a stored one is unknown to the page
    /// </summary>
    private string? _aniListClientSecret;

    /// <summary>
    /// Entered API key of Google Books; a stored one is unknown to the page
    /// </summary>
    private string? _googleBooksApiKey;

    /// <summary>
    /// Whether the stored API key of Google Books is removed when saving
    /// </summary>
    private bool _removeGoogleBooksApiKey;

    /// <summary>
    /// Selected time zone
    /// </summary>
    private string? _timeZone;

    /// <summary>
    /// Whether loading the settings failed
    /// </summary>
    private bool _hasLoadFailed;

    /// <summary>
    /// Result of the last attempt to save, or <see langword="null"/> if there is nothing to report
    /// </summary>
    private SystemSettingsResult? _saveResult;

    /// <summary>
    /// Whether a request is in progress
    /// </summary>
    private bool _isBusy;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Loads and saves the settings
    /// </summary>
    [Inject]
    public required SystemSettingsClient SettingsClient { get; set; }

    /// <summary>
    /// Knows whether the device is online
    /// </summary>
    [Inject]
    public required ConnectivityService Connectivity { get; set; }

    /// <summary>
    /// Whether the page can be operated
    /// </summary>
    private bool CanInteract => _isBusy == false && Connectivity.IsOnline;

    /// <summary>
    /// Whether the settings are being loaded and there is nothing to show yet
    /// </summary>
    private bool IsLoading => _isBusy && _settings == null;

    /// <summary>
    /// Whether clearing the client ID removes the stored client ID and client secret of AniList
    /// </summary>
    private bool CanRemoveAniListClient => string.IsNullOrWhiteSpace(_settings?.AniListClientId) == false
                                           && IsOverridden(SystemSettingsField.AniListClientId) == false
                                           && IsOverridden(SystemSettingsField.AniListClientSecret) == false;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether a setting is fixed by the server configuration
    /// </summary>
    /// <param name="field">Setting</param>
    /// <returns><see langword="true"/> if the setting cannot be changed</returns>
    private bool IsOverridden(SystemSettingsField field)
    {
        return _settings?.OverriddenSettings.Contains(field) == true;
    }

    /// <summary>
    /// Loads the settings unless the device is offline
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadAsync()
    {
        if (CanInteract == false)
        {
            return;
        }

        _isBusy = true;
        _hasLoadFailed = false;

        try
        {
            var result = await SettingsClient.GetAsync();

            if (result.Settings == null)
            {
                _hasLoadFailed = true;
            }
            else
            {
                Show(result.Settings);
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Saves the edited values
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SaveAsync()
    {
        if (CanInteract == false || _settings == null)
        {
            return;
        }

        _isBusy = true;
        _saveResult = null;

        try
        {
            _saveResult = await SettingsClient.SaveAsync(CreateRequest(_settings));

            if (_saveResult.Settings != null)
            {
                Show(_saveResult.Settings);
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Fills the form with settings returned by the server, which become the basis for detecting edited values
    /// </summary>
    /// <param name="settings">Settings</param>
    private void Show(SystemSettingsResponse settings)
    {
        _settings = settings;
        _aniListClientId = settings.AniListClientId;
        _aniListClientSecret = null;
        _googleBooksApiKey = null;
        _removeGoogleBooksApiKey = false;
        _timeZone = settings.TimeZone;
    }

    /// <summary>
    /// Creates a request with the edited values
    /// </summary>
    /// <param name="loaded">Settings the form was filled with</param>
    /// <returns>The request; values that were not edited are <see langword="null"/></returns>
    private UpdateSystemSettingsRequest CreateRequest(SystemSettingsResponse loaded)
    {
        var aniListClientId = _aniListClientId?.Trim() ?? string.Empty;

        // AniList issues the client ID and the client secret as a pair, so a new secret is always stored together with the ID the user sees.
        var isAniListClientIdSent = aniListClientId != (loaded.AniListClientId?.Trim() ?? string.Empty)
                                    || string.IsNullOrWhiteSpace(_aniListClientSecret) == false;

        return new UpdateSystemSettingsRequest
               {
                   AniListClientId = isAniListClientIdSent ? aniListClientId : null,
                   AniListClientSecret = _aniListClientSecret,
                   GoogleBooksApiKey = _googleBooksApiKey,
                   RemoveGoogleBooksApiKey = _removeGoogleBooksApiKey,
                   TimeZone = _timeZone == loaded.TimeZone ? null : _timeZone
               };
    }

    /// <summary>
    /// Renders the page after the connection was lost or has returned, and loads the settings if this has not been possible yet
    /// </summary>
    private void OnConnectivityChanged()
    {
        InvokeAsync(async () =>
                    {
                        StateHasChanged();

                        if (_settings == null)
                        {
                            var loading = LoadAsync();

                            StateHasChanged();

                            await loading;

                            StateHasChanged();
                        }
                    });
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override Task OnInitializedAsync()
    {
        Connectivity.Changed += OnConnectivityChanged;

        return LoadAsync();
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Connectivity.Changed -= OnConnectivityChanged;

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}