namespace Tsundoku.Client.Infrastructure.Controls;

/// <summary>
/// Locks buttons for a moment after the controls of a component have been replaced
/// </summary>
/// <remarks>
/// Controls are replaced in place, so a button can appear under the finger that caused the change. Without the lock, the second tap
/// of a double tap would trigger an action the user has not chosen.
/// </remarks>
public sealed class ControlLock : IDisposable
{
    #region Fields

    /// <summary>
    /// Duration of the lock, which is longer than the pause between the taps of a double tap
    /// </summary>
    private static readonly TimeSpan _duration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Ends a running lock when the component is closed
    /// </summary>
    private readonly CancellationTokenSource _closed = new();

    /// <summary>
    /// State that decided which controls were rendered last, or <see langword="null"/> before the first rendering
    /// </summary>
    private object? _renderedControls;

    /// <summary>
    /// Marks the running lock, or <see langword="null"/> if there is none
    /// </summary>
    private object? _lock;

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Checks whether the buttons are locked
    /// </summary>
    /// <param name="controls">Current state of the component that decides which controls are shown</param>
    /// <returns><see langword="true"/> if a lock is running or the controls differ from the ones rendered last</returns>
    public bool IsLocked(object controls)
    {
        return _lock != null || controls.Equals(_renderedControls) == false;
    }

    /// <summary>
    /// Starts a lock if the controls have been replaced, and waits for its end
    /// </summary>
    /// <param name="controls">State of the component that decided which controls were rendered, which can be compared with another one</param>
    /// <param name="timeProvider">Measures the lock</param>
    /// <returns><see langword="true"/> if the lock has ended, so the component has to render again; <see langword="false"/> if none was started, a newer one is running or the component was closed</returns>
    /// <remarks>
    /// Call this method after the rendering, because rendering many controls can take longer than a double tap.
    /// </remarks>
    public async Task<bool> StartAsync(object controls, TimeProvider timeProvider)
    {
        if (controls.Equals(_renderedControls))
        {
            return false;
        }

        var currentLock = new object();

        _renderedControls = controls;
        _lock = currentLock;

        try
        {
            await Task.Delay(_duration, timeProvider, _closed.Token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        // The controls may have been replaced again in the meantime, which has started another lock.
        if (_lock != currentLock)
        {
            return false;
        }

        _lock = null;

        return true;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _closed.Cancel();
        _closed.Dispose();
    }

    #endregion // IDisposable
}