using Microsoft.JSInterop;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Sound and vibration after a scan. Errors are ignored, because a scan also works without feedback.
/// </summary>
public sealed class ScanFeedback
{
    #region Constants

    /// <summary>
    /// Path of the JavaScript module that plays the sounds
    /// </summary>
    public const string ModulePath = "./js/scan-feedback.js";

    /// <summary>
    /// JavaScript function that prepares the sound with the next tap
    /// </summary>
    public const string StartFunction = "start";

    /// <summary>
    /// JavaScript function that releases the sound
    /// </summary>
    public const string StopFunction = "stop";

    /// <summary>
    /// JavaScript function that gives the signal with a name of <see cref="ReceiveOutcome"/>
    /// </summary>
    public const string SignalFunction = "signal";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// JavaScript runtime of the browser
    /// </summary>
    private readonly IJSRuntime _runtime;

    /// <summary>
    /// JavaScript module, which is kept for the next start, or <see langword="null"/> until it is loaded
    /// </summary>
    private IJSObjectReference? _module;

    /// <summary>
    /// Marks the last start, or <see langword="null"/> if the feedback is stopped
    /// </summary>
    private object? _start;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanFeedback"/> class
    /// </summary>
    /// <param name="runtime">JavaScript runtime of the browser</param>
    public ScanFeedback(IJSRuntime runtime)
    {
        _runtime = runtime;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Loads the module and lets it wait for a tap, because browsers only allow sound after one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task StartAsync()
    {
        var start = new object();

        _start = start;

        try
        {
            _module ??= await _runtime.InvokeAsync<IJSObjectReference>("import", ModulePath);

            // The feedback may have been stopped while the module was loaded.
            if (_start == start)
            {
                await _module.InvokeVoidAsync(StartFunction);
            }
        }
        catch (JSException)
        {
            // The scanner works without feedback, and the next start tries it again.
        }
    }

    /// <summary>
    /// Releases the sound
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task StopAsync()
    {
        _start = null;

        return InvokeAsync(StopFunction);
    }

    /// <summary>
    /// Gives the signal of an outcome
    /// </summary>
    /// <param name="outcome">Outcome</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task SignalAsync(ReceiveOutcome outcome)
    {
        return InvokeAsync(SignalFunction, outcome.ToString());
    }

    /// <summary>
    /// Calls a function of the module if it is loaded
    /// </summary>
    /// <param name="function">Function</param>
    /// <param name="arguments">Arguments</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task InvokeAsync(string function, params object[] arguments)
    {
        if (_module == null)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync(function, arguments);
        }
        catch (JSException)
        {
            // Nothing depends on the feedback.
        }
    }

    #endregion // Methods
}