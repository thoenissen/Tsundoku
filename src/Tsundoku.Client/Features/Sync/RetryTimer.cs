namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Repeats an action after a delay that grows with every repetition
/// </summary>
public sealed class RetryTimer : IDisposable
{
    #region Constants

    /// <summary>
    /// Delay before the first repetition in seconds
    /// </summary>
    public const int InitialDelaySeconds = 5;

    /// <summary>
    /// Maximum delay in seconds
    /// </summary>
    public const int MaxDelaySeconds = 300;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Measures the delay
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Action to repeat
    /// </summary>
    private readonly Action _retry;

    /// <summary>
    /// Delay before the next repetition in seconds
    /// </summary>
    private int _delaySeconds = InitialDelaySeconds;

    /// <summary>
    /// Running timer, or <see langword="null"/> if no repetition is scheduled
    /// </summary>
    private ITimer? _timer;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="RetryTimer"/> class
    /// </summary>
    /// <param name="timeProvider">Measures the delay</param>
    /// <param name="retry">Action to repeat</param>
    public RetryTimer(TimeProvider timeProvider, Action retry)
    {
        _timeProvider = timeProvider;
        _retry = retry;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Schedules the next repetition unless one is already scheduled
    /// </summary>
    public void Schedule()
    {
        _timer ??= _timeProvider.CreateTimer(_ => Retry(), null, TimeSpan.FromSeconds(_delaySeconds), Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// Cancels the scheduled repetition
    /// </summary>
    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    /// <summary>
    /// Cancels the scheduled repetition and starts again with the shortest delay
    /// </summary>
    public void Reset()
    {
        Stop();

        _delaySeconds = InitialDelaySeconds;
    }

    /// <summary>
    /// Runs the action and doubles the delay of the next repetition
    /// </summary>
    private void Retry()
    {
        Stop();

        _delaySeconds = Math.Min(_delaySeconds * 2, MaxDelaySeconds);

        _retry();
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Stop();
    }

    #endregion // IDisposable
}