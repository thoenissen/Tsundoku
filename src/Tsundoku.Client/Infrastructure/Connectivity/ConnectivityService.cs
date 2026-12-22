using Microsoft.JSInterop;

namespace Tsundoku.Client.Infrastructure.Connectivity;

/// <summary>
/// Knows whether the device has a network connection, so that features that need the server can be disabled while offline
/// </summary>
/// <remarks>
/// The browser only knows about the network of the device. A server that cannot be reached is reported by the failed request.
/// </remarks>
public sealed class ConnectivityService
{
    #region Constants

    /// <summary>
    /// JavaScript function that returns whether the browser is online and reports every change to the passed reference
    /// </summary>
    public const string SubscribeFunction = "tsundoku.connectivity.subscribe";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// JavaScript runtime of the browser
    /// </summary>
    private readonly IJSRuntime _jsRuntime;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectivityService"/> class
    /// </summary>
    /// <param name="jsRuntime">JavaScript runtime of the browser</param>
    public ConnectivityService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    #endregion // Constructor

    #region Events

    /// <summary>
    /// Raised after <see cref="IsOnline"/> has changed
    /// </summary>
    public event Action? Changed;

    #endregion // Events

    #region Properties

    /// <summary>
    /// Whether the device is online, which is assumed until the browser reports otherwise
    /// </summary>
    public bool IsOnline { get; private set; } = true;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Starts observing the connection for the lifetime of the application
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task InitializeAsync()
    {
        var reference = DotNetObjectReference.Create(this);

        try
        {
            IsOnline = await _jsRuntime.InvokeAsync<bool>(SubscribeFunction, reference);
        }
        catch (JSException)
        {
            // Without the information the features stay enabled, and a missing connection is reported by their requests.
            reference.Dispose();
        }
    }

    /// <summary>
    /// Called by the browser when the connection is lost or returns
    /// </summary>
    /// <param name="isOnline">Whether the device is online</param>
    [JSInvokable]
    public void OnConnectivityChanged(bool isOnline)
    {
        if (isOnline != IsOnline)
        {
            IsOnline = isOnline;

            Changed?.Invoke();
        }
    }

    #endregion // Methods
}