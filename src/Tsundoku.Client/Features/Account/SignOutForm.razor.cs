using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Infrastructure.Localization;

namespace Tsundoku.Client.Features.Account;

/// <summary>
/// Button that removes all data of the user from the device and signs out
/// </summary>
/// <remarks>
/// Only the server can end the session, so the button is disabled while offline. Changes that are not sent yet are lost with the data, so the
/// user is asked before.
/// </remarks>
public partial class SignOutForm : IDisposable
{
    #region Constants

    /// <summary>
    /// JavaScript function that posts a form, which leaves the page
    /// </summary>
    public const string SubmitFunction = "tsundoku.submitForm";

    /// <summary>
    /// JavaScript function that asks the user a question with the dialog of the browser
    /// </summary>
    public const string ConfirmFunction = "confirm";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Form posted to the server
    /// </summary>
    private ElementReference _form;

    /// <summary>
    /// Whether the user is being asked or the data is being removed and the form is about to be posted
    /// </summary>
    private bool _isSigningOut;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Whether only an icon is shown, as in the app bar
    /// </summary>
    [Parameter]
    public bool IsIconOnly { get; set; }

    /// <summary>
    /// Data stored on the device
    /// </summary>
    [Inject]
    public required LocalStore LocalStore { get; set; }

    /// <summary>
    /// Knows the changes that are not sent yet
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Access to the culture stored on the device
    /// </summary>
    [Inject]
    public required CultureService CultureService { get; set; }

    /// <summary>
    /// Knows whether the device is online
    /// </summary>
    [Inject]
    public required ConnectivityService Connectivity { get; set; }

    /// <summary>
    /// JavaScript runtime of the browser
    /// </summary>
    [Inject]
    public required IJSRuntime JSRuntime { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Asks the user if changes would be lost, removes the data from the device and posts the form
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SignOutAsync()
    {
        // The connection can be lost, and a second tap can arrive, before the button is rendered as disabled.
        if (_isSigningOut
            || Connectivity.IsOnline == false)
        {
            return;
        }

        _isSigningOut = true;

        try
        {
            if (await ConfirmLossAsync() == false)
            {
                return;
            }

            await LocalStore.ClearAsync();
            await CultureService.ForgetAsync();
            await JSRuntime.InvokeVoidAsync(SubmitFunction, _form);
        }
        catch (JSException)
        {
            // The page was not left, so the user can try it again.
        }
        finally
        {
            // Posting the form only starts to leave the page. The user can stop that, so the button must stay usable.
            _isSigningOut = false;
        }
    }

    /// <summary>
    /// Asks whether the changes that are not sent yet may be lost
    /// </summary>
    /// <returns><see langword="true"/> if there are none or the user agrees; <see langword="false"/> also if the question cannot be asked</returns>
    private async Task<bool> ConfirmLossAsync()
    {
        var count = Store.WaitingCount;

        if (count == 0)
        {
            return true;
        }

        try
        {
            return await JSRuntime.InvokeAsync<bool>(ConfirmFunction, L["Account.ConfirmSignOut", count].Value);
        }
        catch (JSException)
        {
            return false;
        }
    }

    /// <summary>
    /// Renders the button after the connection was lost or has returned
    /// </summary>
    private void OnConnectivityChanged()
    {
        InvokeAsync(StateHasChanged);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Connectivity.Changed += OnConnectivityChanged;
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