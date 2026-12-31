using Microsoft.Extensions.Time.Testing;

using Tsundoku.Server.Features.Progress;

namespace Tsundoku.Server.Tests.Features.Progress;

/// <summary>
/// Tests the limit of the manual synchronizations
/// </summary>
public sealed class ReadingProgressSyncThrottleTests
{
    #region Fields

    /// <summary>
    /// Clock of the throttle
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new();

    /// <summary>
    /// Throttle under test
    /// </summary>
    private readonly ReadingProgressSyncThrottle _throttle;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressSyncThrottleTests"/> class
    /// </summary>
    public ReadingProgressSyncThrottleTests()
    {
        _throttle = new ReadingProgressSyncThrottle(_timeProvider);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A second attempt within 60 seconds is refused with the remaining time, and a refused one does not prolong the wait
    /// </summary>
    [Fact]
    public void SecondAttemptWaitsForRemainingTime()
    {
        var userId = Guid.CreateVersion7();

        Assert.Null(_throttle.TryStart(userId));
        Assert.Equal(TimeSpan.FromSeconds(60), _throttle.TryStart(userId));

        _timeProvider.Advance(TimeSpan.FromSeconds(59));

        Assert.Equal(TimeSpan.FromSeconds(1), _throttle.TryStart(userId));

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Null(_throttle.TryStart(userId));
        Assert.Equal(TimeSpan.FromSeconds(60), _throttle.TryStart(userId));
    }

    /// <summary>
    /// Every user has a limit of their own
    /// </summary>
    [Fact]
    public void UsersAreIndependent()
    {
        Assert.Null(_throttle.TryStart(Guid.CreateVersion7()));
        Assert.Null(_throttle.TryStart(Guid.CreateVersion7()));
    }

    /// <summary>
    /// Only one of several simultaneous attempts of a user may start
    /// </summary>
    [Fact]
    public void SimultaneousAttemptsStartOnce()
    {
        var userId = Guid.CreateVersion7();
        var started = 0;

        Parallel.For(0,
                     1000,
                     _ =>
                     {
                         if (_throttle.TryStart(userId) == null)
                         {
                             Interlocked.Increment(ref started);
                         }
                     });

        Assert.Equal(1, started);
    }

    #endregion // Methods
}