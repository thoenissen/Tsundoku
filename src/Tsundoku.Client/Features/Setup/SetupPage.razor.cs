using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Account;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// First-run setup wizard, which configures the sign-in through the OpenID Connect provider
/// </summary>
public partial class SetupPage
{
    #region Fields

    /// <summary>
    /// Entered settings
    /// </summary>
    private readonly SetupRequest _settings = new();

    /// <summary>
    /// Current step of the wizard
    /// </summary>
    private SetupStep _step = SetupStep.Loading;

    /// <summary>
    /// Entered setup token
    /// </summary>
    private string? _token;

    /// <summary>
    /// Reason why the server rejected the last request
    /// </summary>
    private SetupError? _error;

    /// <summary>
    /// Whether the server could not be reached by the last request
    /// </summary>
    private bool _hasConnectionError;

    /// <summary>
    /// Whether a request is in progress
    /// </summary>
    private bool _isBusy;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Accesses the setup API
    /// </summary>
    [Inject]
    public required SetupClient SetupClient { get; set; }

    /// <summary>
    /// Navigates to the sign-in after the setup
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// Redirect URI to configure at the provider
    /// </summary>
    private string RedirectUri => $"{BaseUrl}/signin-oidc";

    /// <summary>
    /// Post-logout redirect URI to configure at the provider
    /// </summary>
    private string PostLogoutRedirectUri => $"{BaseUrl}/signout-callback-oidc";

    /// <summary>
    /// Entered public base URL without a trailing slash
    /// </summary>
    private string BaseUrl => _settings.PublicBaseUrl?.Trim().TrimEnd('/') ?? string.Empty;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks the setup token and continues with the settings
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task VerifyTokenAsync()
    {
        var result = await SendAsync(() => SetupClient.VerifyTokenAsync(_token));

        if (result.Succeeded)
        {
            _step = SetupStep.Settings;
        }
    }

    /// <summary>
    /// Stores the settings and redirects to the sign-in
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task CompleteAsync()
    {
        var result = await SendAsync(() => SetupClient.CompleteAsync(_token, _settings));

        if (result.Succeeded)
        {
            _step = SetupStep.Completed;

            Navigation.NavigateTo(AccountService.GetLoginUrl("/"), true);
        }
        else if (result.Error == SetupError.InvalidSetupToken)
        {
            _step = SetupStep.Token;
        }
    }

    /// <summary>
    /// Sends a request and records its outcome
    /// </summary>
    /// <param name="send">Sends the request</param>
    /// <returns>The result of the request</returns>
    private async Task<SetupResult> SendAsync(Func<Task<SetupResult>> send)
    {
        _isBusy = true;
        _error = null;
        _hasConnectionError = false;

        try
        {
            var result = await send();

            if (result.Succeeded == false)
            {
                _error = result.Error;
                _hasConnectionError = result.Error == null;
            }

            return result;
        }
        finally
        {
            _isBusy = false;
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        var status = await SetupClient.GetStatusAsync();

        if (status == null)
        {
            _step = SetupStep.Unavailable;

            return;
        }

        _settings.PublicBaseUrl = status.SuggestedPublicBaseUrl;
        _step = SetupStep.Token;
    }

    #endregion // ComponentBase
}