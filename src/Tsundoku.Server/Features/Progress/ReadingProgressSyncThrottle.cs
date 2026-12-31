namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Limits how often a user can synchronize the reading progress manually
/// </summary>
/// <remarks>
/// The state is kept in memory, so it is empty after a restart.
/// </remarks>
public sealed class ReadingProgressSyncThrottle
{
    #region Fields

    /// <summary>
    /// Time between the starts of two manual synchronizations of a user
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Provides the current time
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Lock protecting the state
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Start of the last manual synchronization by the identifier of the user
    /// </summary>
    private readonly Dictionary<Guid, DateTimeOffset> _starts = [];

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressSyncThrottle"/> class
    /// </summary>
    /// <param name="timeProvider">Provides the current time</param>
    public ReadingProgressSyncThrottle(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Records the start of a manual synchronization unless the last one of the user started too recently
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <returns><see langword="null"/> if the synchronization may start; otherwise the time to wait</returns>
    /// <remarks>
    /// Checking and recording is one step, so only one of two simultaneous requests starts a synchronization.
    /// </remarks>
    public TimeSpan? TryStart(Guid userId)
    {
        lock (_lock)
        {
            var now = _timeProvider.GetUtcNow();

            if (_starts.TryGetValue(userId, out var start)
                && start + Interval > now)
            {
                return start + Interval - now;
            }

            _starts[userId] = now;

            return null;
        }
    }

    #endregion // Methods
}