using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Infrastructure.Localization;

namespace Tsundoku.Client.Layout;

/// <summary>
/// Layout of the application with the app bar and the navigation
/// </summary>
public partial class MainLayout
{
    #region Properties

    /// <summary>
    /// Accesses the account of the signed-in user
    /// </summary>
    [Inject]
    public required AccountService AccountService { get; set; }

    /// <summary>
    /// Applies the culture of the signed-in user
    /// </summary>
    [Inject]
    public required CultureService CultureService { get; set; }

    #endregion // Properties

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        var result = await AccountService.GetCurrentUserAsync();

        if (result.User != null)
        {
            await CultureService.SynchronizeAsync(result.User.Culture);
        }
    }

    #endregion // ComponentBase
}