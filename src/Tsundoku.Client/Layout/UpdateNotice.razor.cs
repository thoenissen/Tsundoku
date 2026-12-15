using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Tsundoku.Client.Layout;

/// <summary>
/// Notice shown when the service worker has installed a new version of the application
/// </summary>
public partial class UpdateNotice : IAsyncDisposable
{
    #region Constants

    /// <summary>
    /// JavaScript function subscribing to available updates
    /// </summary>
    public const string SubscribeFunction = "tsundoku.serviceWorker.subscribe";

    /// <summary>
    /// JavaScript function ending the subscription
    /// </summary>
    public const string UnsubscribeFunction = "tsundoku.serviceWorker.unsubscribe";

    /// <summary>
    /// JavaScript function activating the new version and reloading the application
    /// </summary>
    public const string ActivateUpdateFunction = "tsundoku.serviceWorker.activateUpdate";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Reference passed to JavaScript to report available updates
    /// </summary>
    private DotNetObjectReference<UpdateNotice>? _reference;

    /// <summary>
    /// Whether a new version is available
    /// </summary>
    private bool _isUpdateAvailable;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// JavaScript runtime of the browser
    /// </summary>
    [Inject]
    public required IJSRuntime JSRuntime { get; set; }

    /// <summary>
    /// Reloads the application if the new version cannot be activated by the service worker
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Called by the service worker registration when a new version is installed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [JSInvokable]
    public Task OnUpdateAvailable()
    {
        _isUpdateAvailable = true;

        return InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Activates the new version, which reloads the application
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ReloadAsync()
    {
        try
        {
            await JSRuntime.InvokeVoidAsync(ActivateUpdateFunction);
        }
        catch (JSException)
        {
            Navigation.Refresh(true);
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _reference = DotNetObjectReference.Create(this);

            try
            {
                await JSRuntime.InvokeVoidAsync(SubscribeFunction, _reference);
            }
            catch (JSException)
            {
                _reference.Dispose();
                _reference = null;
            }
        }
    }

    #endregion // ComponentBase

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_reference != null)
        {
            try
            {
                await JSRuntime.InvokeVoidAsync(UnsubscribeFunction);
            }
            catch (JSException)
            {
                // The subscription ends with the page anyway.
            }

            _reference.Dispose();
            _reference = null;
        }

        GC.SuppressFinalize(this);
    }

    #endregion // IAsyncDisposable
}