using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Account;

/// <summary>
/// Shown instead of a page the user is not authorized for: opens the setup wizard or the sign-in, or reports an unreachable server
/// </summary>
public partial class AuthenticationRedirect
{
    #region Fields

    /// <summary>
    /// Whether the server cannot be reached
    /// </summary>
    private bool _isUnavailable;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Accesses the account of the signed-in user
    /// </summary>
    [Inject]
    public required AccountService AccountService { get; set; }

    /// <summary>
    /// Navigates to the target of the redirect
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Loads the application again
    /// </summary>
    private void Retry()
    {
        Navigation.Refresh(true);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        var result = await AccountService.GetCurrentUserAsync();

        switch (result.Status)
        {
            case CurrentUserStatus.SetupRequired:
                {
                    Navigation.NavigateTo("setup");
                }
                break;

            case CurrentUserStatus.Unauthenticated:
                {
                    var returnUrl = "/" + Navigation.ToBaseRelativePath(Navigation.Uri);

                    Navigation.NavigateTo(AccountService.GetLoginUrl(returnUrl), true);
                }
                break;

            default:
                {
                    _isUnavailable = true;
                }
                break;
        }
    }

    #endregion // ComponentBase
}