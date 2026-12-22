using System.Net;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Tracks the rate limit of AniList for all requests of the server
/// </summary>
public sealed class AniListRateLimiter
{
    #region Constants

    /// <summary>
    /// Header with the number of requests left in the current window
    /// </summary>
    private const string RemainingHeader = "X-RateLimit-Remaining";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Length of the window in which AniList counts requests
    /// </summary>
    private static readonly TimeSpan _window = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Option of a request with the time at which it has to be finished
    /// </summary>
    private static readonly HttpRequestOptionsKey<DateTimeOffset> _deadlineKey = new("Tsundoku.AniList.Deadline");

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Lock protecting the state
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Time of the first response in the current window
    /// </summary>
    /// <remarks>
    /// Successful responses of AniList do not contain the end of the window, so it is derived from this time.
    /// </remarks>
    private DateTimeOffset? _windowStart;

    /// <summary>
    /// Time until which no request may be sent
    /// </summary>
    private DateTimeOffset _blockedUntil = DateTimeOffset.MinValue;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListRateLimiter"/> class
    /// </summary>
    /// <param name="timeProvider">Time provider</param>
    public AniListRateLimiter(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Time until which no request may be sent; it is in the past if requests are allowed
    /// </summary>
    public DateTimeOffset BlockedUntil
    {
        get
        {
            lock (_lock)
            {
                return _blockedUntil;
            }
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Starts the total time a request may take, including retries and waiting for the rate limit
    /// </summary>
    /// <param name="request">Request about to be sent</param>
    public void StartDeadline(HttpRequestMessage request)
    {
        request.Options.Set(_deadlineKey, _timeProvider.GetUtcNow() + AniListExtensions.TotalTimeout);
    }

    /// <summary>
    /// Checks whether a request may wait before its next attempt
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="delay">Time to wait</param>
    /// <returns><see langword="true"/> if the wait and one attempt fit into the remaining time of the request</returns>
    public bool CanWait(HttpRequestMessage request, TimeSpan delay)
    {
        return request.Options.TryGetValue(_deadlineKey, out var deadline)
               && delay <= deadline - _timeProvider.GetUtcNow() - AniListExtensions.AttemptTimeout;
    }

    /// <summary>
    /// Gets the time to wait after a response with the status code 429
    /// </summary>
    /// <param name="response">Response</param>
    /// <returns>The indicated delay, or the length of a window if the response does not indicate one</returns>
    public TimeSpan GetRetryDelay(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        var delay = retryAfter?.Delta ?? retryAfter?.Date - _timeProvider.GetUtcNow() ?? _window;

        return delay > TimeSpan.Zero
                   ? delay
                   : TimeSpan.Zero;
    }

    /// <summary>
    /// Updates the state with a response of AniList
    /// </summary>
    /// <param name="response">Response</param>
    public void Update(HttpResponseMessage response)
    {
        var now = _timeProvider.GetUtcNow();

        lock (_lock)
        {
            if (_windowStart == null || now - _windowStart >= _window)
            {
                _windowStart = now;
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                BlockUntil(now + GetRetryDelay(response));
            }
            else if (response.Headers.TryGetValues(RemainingHeader, out var values)
                     && values.FirstOrDefault() == "0")
            {
                BlockUntil(_windowStart.Value + _window);
            }
        }
    }

    /// <summary>
    /// Blocks requests without shortening an existing block
    /// </summary>
    /// <param name="time">Time until which no request may be sent</param>
    private void BlockUntil(DateTimeOffset time)
    {
        if (time > _blockedUntil)
        {
            _blockedUntil = time;
        }
    }

    #endregion // Methods
}