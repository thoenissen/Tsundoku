using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Reads the ISBN of books with the camera. The camera starts when the user taps the button, never by itself.
/// </summary>
public partial class BarcodeScanner : IAsyncDisposable
{
    #region Constants

    /// <summary>
    /// Path of the JavaScript module that controls the camera and decodes its image
    /// </summary>
    public const string ModulePath = "./js/barcode-scanner.js";

    /// <summary>
    /// JavaScript function of the module creating the scanner
    /// </summary>
    public const string CreateFunction = "createScanner";

    /// <summary>
    /// JavaScript function of the scanner starting the camera
    /// </summary>
    public const string StartFunction = "start";

    /// <summary>
    /// JavaScript function of the scanner stopping the camera
    /// </summary>
    public const string StopFunction = "stop";

    /// <summary>
    /// JavaScript function of the scanner switching the light
    /// </summary>
    public const string SetTorchFunction = "setTorch";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time without a read after which an ISBN counts as scanned again
    /// </summary>
    private static readonly TimeSpan _repeatPause = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Timestamp of the last read by ISBN. Two books in the image are read alternately, so one last ISBN is not enough.
    /// </summary>
    private readonly Dictionary<string, long> _lastReads = new(StringComparer.Ordinal);

    /// <summary>
    /// Element showing the image of the camera
    /// </summary>
    private ElementReference _video;

    /// <summary>
    /// Reference passed to JavaScript to report barcodes
    /// </summary>
    private DotNetObjectReference<BarcodeScanner>? _reference;

    /// <summary>
    /// Running or completed attempt to load the scanner; <see langword="null"/> after a failure
    /// </summary>
    private Task<bool>? _loading;

    /// <summary>
    /// JavaScript module
    /// </summary>
    private IJSObjectReference? _module;

    /// <summary>
    /// Scanner created by the JavaScript module
    /// </summary>
    private IJSObjectReference? _scanner;

    /// <summary>
    /// State of the scanner
    /// </summary>
    private BarcodeScannerState _state;

    /// <summary>
    /// Whether the light of the running camera can be switched
    /// </summary>
    private bool _hasTorch;

    /// <summary>
    /// Whether the light is on
    /// </summary>
    private bool _isTorchOn;

    /// <summary>
    /// Whether the component has been removed
    /// </summary>
    private bool _isDisposed;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Raised with the 13 digits of a scanned ISBN
    /// </summary>
    [Parameter]
    [EditorRequired]
    public EventCallback<string> OnIsbnScanned { get; set; }

    /// <summary>
    /// JavaScript runtime of the browser
    /// </summary>
    [Inject]
    public required IJSRuntime JSRuntime { get; set; }

    /// <summary>
    /// Clock used to recognize repeated reads
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    /// <summary>
    /// Visibility of the camera image; already visible while the camera starts, because iOS does not reliably play a hidden video
    /// </summary>
    private bool IsCameraVisible => _state is BarcodeScannerState.Starting or BarcodeScannerState.Running;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Called by the JavaScript module with the texts of all barcodes in an image of the camera
    /// </summary>
    /// <param name="texts">Texts of the barcodes</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [JSInvokable]
    public Task OnBarcodesRead(string[] texts)
    {
        return InvokeAsync(() => RaiseScannedAsync(texts));
    }

    /// <summary>
    /// Called by the JavaScript module when the camera has stopped by itself, for example because the app is in the background
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [JSInvokable]
    public Task OnCameraStopped()
    {
        return InvokeAsync(() =>
                           {
                               _state = BarcodeScannerState.Idle;

                               StateHasChanged();
                           });
    }

    /// <summary>
    /// Raises the event for every new ISBN among the texts
    /// </summary>
    /// <param name="texts">Texts of the barcodes</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RaiseScannedAsync(string[] texts)
    {
        if (_state != BarcodeScannerState.Running)
        {
            return;
        }

        // All reads are recorded before the first event, so a slow handler does not delay the record of the others.
        var scanned = texts.Where(Isbn13.IsValid)
                           .Where(RegisterRead)
                           .ToList();

        foreach (var isbn in scanned)
        {
            await OnIsbnScanned.InvokeAsync(isbn);
        }
    }

    /// <summary>
    /// Records the read of an ISBN. Every read extends the pause, so a book held in front of the camera counts once, however long.
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns><see langword="true"/> if the ISBN counts as scanned, <see langword="false"/> if the read is a repetition</returns>
    private bool RegisterRead(string isbn)
    {
        var isRepetition = _lastReads.TryGetValue(isbn, out var lastRead)
                           && TimeProvider.GetElapsedTime(lastRead) < _repeatPause;

        _lastReads[isbn] = TimeProvider.GetTimestamp();

        return isRepetition == false;
    }

    /// <summary>
    /// Starts the camera
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task StartAsync()
    {
        if (IsCameraVisible)
        {
            return;
        }

        _state = BarcodeScannerState.Starting;
        _hasTorch = false;
        _isTorchOn = false;
        _lastReads.Clear();

        if (await EnsureLoadedAsync() == false
            || _scanner == null)
        {
            _state = BarcodeScannerState.Failed;

            return;
        }

        try
        {
            var start = await _scanner.InvokeAsync<BarcodeScannerStart>(StartFunction);

            _state = start.State;
            _hasTorch = start.HasTorch;
        }
        catch (JSException)
        {
            _state = BarcodeScannerState.Failed;
        }
    }

    /// <summary>
    /// Stops the camera
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task StopAsync()
    {
        _state = BarcodeScannerState.Idle;

        if (_scanner == null)
        {
            return;
        }

        try
        {
            await _scanner.InvokeVoidAsync(StopFunction);
        }
        catch (JSException)
        {
            // Nothing can be done about it here, and the next start stops the camera first.
        }
    }

    /// <summary>
    /// Switches the light on or off
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SwitchTorchAsync()
    {
        var isOn = _isTorchOn == false;

        if (_scanner == null)
        {
            return;
        }

        try
        {
            if (await _scanner.InvokeAsync<bool>(SetTorchFunction, isOn))
            {
                _isTorchOn = isOn;
            }
        }
        catch (JSException)
        {
            // The light keeps its state, which the button still shows.
        }
    }

    /// <summary>
    /// Loads the scanner unless it is loaded or being loaded. An attempt after a failure loads it again.
    /// </summary>
    /// <returns><see langword="true"/> if the scanner can be used</returns>
    private async Task<bool> EnsureLoadedAsync()
    {
        _loading ??= LoadAsync();

        var isLoaded = await _loading;

        if (isLoaded == false)
        {
            _loading = null;
        }

        return isLoaded;
    }

    /// <summary>
    /// Imports the JavaScript module and creates the scanner
    /// </summary>
    /// <returns><see langword="true"/> if the scanner can be used</returns>
    private async Task<bool> LoadAsync()
    {
        try
        {
            _module ??= await JSRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);

            // The user may have left the page while the module was loaded.
            if (_isDisposed == false)
            {
                _reference ??= DotNetObjectReference.Create(this);
                _scanner = await _module.InvokeAsync<IJSObjectReference>(CreateFunction, _video, _reference);
            }
        }
        catch (JSException)
        {
            return false;
        }

        if (_isDisposed)
        {
            await ReleaseAsync();

            return false;
        }

        return true;
    }

    /// <summary>
    /// Stops the camera and releases the references to JavaScript
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ReleaseAsync()
    {
        var scanner = _scanner;
        var module = _module;

        _scanner = null;
        _module = null;

        try
        {
            if (scanner != null)
            {
                await scanner.InvokeVoidAsync(StopFunction);
                await scanner.DisposeAsync();
            }

            if (module != null)
            {
                await module.DisposeAsync();
            }
        }
        catch (JSException)
        {
            // The references end with the page anyway.
        }

        _reference?.Dispose();
        _reference = null;
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Loaded in advance, so that a tap only has to start the camera. A failure is shown after the tap, which tries it again.
        if (firstRender)
        {
            await EnsureLoadedAsync();
        }
    }

    #endregion // ComponentBase

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _isDisposed = true;

        await ReleaseAsync();

        GC.SuppressFinalize(this);
    }

    #endregion // IAsyncDisposable
}