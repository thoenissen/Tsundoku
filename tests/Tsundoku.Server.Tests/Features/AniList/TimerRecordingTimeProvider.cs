using System.Threading.Channels;

using Microsoft.Extensions.Time.Testing;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Controllable time provider that reports when a delay has started, so a test can advance the clock without a race
/// </summary>
public sealed class TimerRecordingTimeProvider : FakeTimeProvider
{
    #region Constants

    /// <summary>
    /// Real time in seconds after which waiting for a delay fails
    /// </summary>
    private const int WaitTimeoutSeconds = 30;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Due times of the started timers
    /// </summary>
    private readonly Channel<TimeSpan> _dueTimes = Channel.CreateUnbounded<TimeSpan>();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Waits until the next delay has started
    /// </summary>
    /// <returns>Length of the delay</returns>
    public async Task<TimeSpan> WaitForDelayAsync()
    {
        return await _dueTimes.Reader
                              .ReadAsync(TestContext.Current.CancellationToken)
                              .AsTask()
                              .WaitAsync(TimeSpan.FromSeconds(WaitTimeoutSeconds), TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Waits until the next delay has started and checks its length
    /// </summary>
    /// <param name="seconds">Expected length of the delay in seconds</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task WaitForDelayAsync(int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), await WaitForDelayAsync());
    }

    /// <summary>
    /// Advances the clock
    /// </summary>
    /// <param name="seconds">Time in seconds</param>
    public void AdvanceSeconds(int seconds)
    {
        Advance(TimeSpan.FromSeconds(seconds));
    }

    #endregion // Methods

    #region TimeProvider

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);

        if (dueTime > TimeSpan.Zero)
        {
            _dueTimes.Writer.TryWrite(dueTime);
        }

        return timer;
    }

    #endregion // TimeProvider
}