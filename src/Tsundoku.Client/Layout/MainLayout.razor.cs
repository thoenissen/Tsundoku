using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Features.Sync;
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

    /// <summary>
    /// Loads the collection of the signed-in user into the client
    /// </summary>
    [Inject]
    public required SyncService SyncService { get; set; }

    #endregion // Properties

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        var result = await AccountService.GetCurrentUserAsync();

        if (result.User != null)
        {
            await CultureService.SynchronizeAsync(result.User.Culture);
            await SyncService.PullAsync();
        }
    }

    #endregion // ComponentBase
}