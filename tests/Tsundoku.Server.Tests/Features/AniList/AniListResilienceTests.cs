using System.Globalization;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Server.Features.AniList;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests the rate limit handling and the resilience pipeline of <see cref="AniListClient"/>
/// </summary>
public sealed class AniListResilienceTests : IAsyncDisposable
{
    #region Constants

    /// <summary>
    /// Real time in seconds after which a search fails
    /// </summary>
    private const int SearchTimeoutSeconds = 30;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Stubbed AniList
    /// </summary>
    private readonly FakeAniListServer _server = new();

    /// <summary>
    /// Clock of the client
    /// </summary>
    private readonly TimerRecordingTimeProvider _timeProvider = new();

    /// <summary>
    /// Cancels the searches of the test
    /// </summary>
    private readonly CancellationTokenSource _cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

    /// <summary>
    /// Searches started by the test
    /// </summary>
    private readonly List<Task> _searches = [];

    /// <summary>
    /// Services of the client
    /// </summary>
    private readonly ServiceProvider _services;

    /// <summary>
    /// Client under test
    /// </summary>
    private readonly AniListClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListResilienceTests"/> class
    /// </summary>
    public AniListResilienceTests()
    {
        _services = CreateServices(_ =>
                                   {
                                   });
        _client = _services.GetRequiredService<AniListClient>();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A request rejected because of the rate limit is repeated after the indicated delay, not earlier
    /// </summary>
    /// <param name="isDate">Whether the delay is indicated as a date instead of seconds</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TooManyRequestsIsRetriedAfterIndicatedDelay(bool isDate)
    {
        _server.RespondTooManyRequests(isDate
                                           ? _timeProvider.GetUtcNow().AddSeconds(30).ToString("R", CultureInfo.InvariantCulture)
                                           : "30");
        _server.Respond(200, FakeAniListServer.SearchResult);

        var search = SearchAsync();

        await _timeProvider.WaitForDelayAsync(30);

        _timeProvider.AdvanceSeconds(29);

        Assert.False(search.IsCompleted);
        Assert.Single(_server.Requests);

        _timeProvider.AdvanceSeconds(1);

        Assert.Equal(3, (await search).Count);
        Assert.Equal(2, _server.Requests.Count);
    }

    /// <summary>
    /// Without an indicated delay, the request is repeated after the window of the rate limit
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TooManyRequestsWithoutDelayWaitsOneWindow()
    {
        _server.RespondTooManyRequests(null);
        _server.Respond(200, FakeAniListServer.SearchResult);

        var search = SearchAsync();

        await _timeProvider.WaitForDelayAsync(60);

        _timeProvider.AdvanceSeconds(60);

        Assert.Equal(3, (await search).Count);
        Assert.Equal(2, _server.Requests.Count);
    }

    /// <summary>
    /// A rate limit that outlasts the retries is reported with its delay instead of ending in a timeout
    /// </summary>
    /// <param name="retryAfter">Value of the header <c>Retry-After</c></param>
    /// <param name="delay">Expected delay in seconds</param>
    /// <param name="requests">Expected number of requests</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null, 60, 2)]
    [InlineData("60", 60, 2)]
    [InlineData("30", 30, 3)]
    [InlineData("20", 20, 4)]
    public async Task PersistentRateLimitIsReported(string? retryAfter, int delay, int requests)
    {
        _server.RespondTooManyRequests(retryAfter);

        var start = _timeProvider.GetUtcNow();
        var search = SearchAsync();

        for (var retry = 1; retry < requests; retry++)
        {
            await _timeProvider.WaitForDelayAsync(delay);

            _timeProvider.AdvanceSeconds(delay);
        }

        var exception = await Assert.ThrowsAsync<AniListException>(() => search);

        Assert.Equal(TimeSpan.FromSeconds(delay), exception.RetryAfter);
        Assert.Equal(requests, _server.Requests.Count);
        Assert.Equal(TimeSpan.FromSeconds(60), _timeProvider.GetUtcNow() - start);
    }

    /// <summary>
    /// A request that waited for the rate limit of another request reports the delay if the limit persists
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WaitingRequestIsReportedWhenLimitPersists()
    {
        _server.RespondTooManyRequests("60");

        var first = SearchAsync();

        await _timeProvider.WaitForDelayAsync(60);

        var second = SearchAsync();

        await _timeProvider.WaitForDelayAsync(60);

        _timeProvider.AdvanceSeconds(60);

        var firstException = await Assert.ThrowsAsync<AniListException>(() => first);
        var secondException = await Assert.ThrowsAsync<AniListException>(() => second);

        Assert.Equal(TimeSpan.FromSeconds(60), firstException.RetryAfter);
        Assert.Equal(TimeSpan.FromSeconds(60), secondException.RetryAfter);
    }

    /// <summary>
    /// A delay that does not fit into the time of a request is reported at once and blocks further requests
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LongDelayIsNotRetried()
    {
        _server.RespondTooManyRequests("300");

        for (var call = 0; call < 2; call++)
        {
            var exception = await Assert.ThrowsAsync<AniListException>(SearchAsync);

            Assert.Equal(TimeSpan.FromSeconds(300), exception.RetryAfter);
            Assert.Single(_server.Requests);
        }
    }

    /// <summary>
    /// While one request waits for the rate limit, other requests are not sent either
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TooManyRequestsBlocksOtherRequests()
    {
        _server.RespondTooManyRequests("30");
        _server.Respond(200, FakeAniListServer.SearchResult);

        var first = SearchAsync();

        await _timeProvider.WaitForDelayAsync(30);

        _timeProvider.AdvanceSeconds(10);

        var second = SearchAsync();

        await _timeProvider.WaitForDelayAsync(20);

        _timeProvider.AdvanceSeconds(19);

        Assert.False(first.IsCompleted);
        Assert.False(second.IsCompleted);
        Assert.Single(_server.Requests);

        _timeProvider.AdvanceSeconds(1);

        await first;
        await second;

        Assert.Equal(3, _server.Requests.Count);
    }

    /// <summary>
    /// When no request is left, the next one waits for the rest of the window that began with the first response
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExhaustedLimitDelaysNextRequestUntilWindowEnds()
    {
        _server.Respond(200, FakeAniListServer.SearchResult, ("X-RateLimit-Remaining", "5"));
        _server.Respond(200, FakeAniListServer.SearchResult, ("X-RateLimit-Remaining", "0"));
        _server.Respond(200, FakeAniListServer.SearchResult, ("X-RateLimit-Remaining", "29"));

        await SearchAsync();

        _timeProvider.AdvanceSeconds(20);

        await SearchAsync();

        var search = SearchAsync();

        await _timeProvider.WaitForDelayAsync(40);

        _timeProvider.AdvanceSeconds(39);

        Assert.False(search.IsCompleted);
        Assert.Equal(2, _server.Requests.Count);

        _timeProvider.AdvanceSeconds(1);

        await search;

        Assert.Equal(3, _server.Requests.Count);
    }

    /// <summary>
    /// A response after the end of a window starts a new one, which determines how long an exhausted limit lasts
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExhaustedLimitInLaterWindowDelaysNextRequestUntilThatWindowEnds()
    {
        _server.Respond(200, FakeAniListServer.SearchResult, ("X-RateLimit-Remaining", "29"));
        _server.Respond(200, FakeAniListServer.SearchResult, ("X-RateLimit-Remaining", "5"));
        _server.Respond(200, FakeAniListServer.SearchResult, ("X-RateLimit-Remaining", "0"));
        _server.Respond(200, FakeAniListServer.SearchResult, ("X-RateLimit-Remaining", "29"));

        await SearchAsync();

        _timeProvider.AdvanceSeconds(100);

        await SearchAsync();

        _timeProvider.AdvanceSeconds(20);

        await SearchAsync();

        var search = SearchAsync();

        await _timeProvider.WaitForDelayAsync(40);

        _timeProvider.AdvanceSeconds(39);

        Assert.False(search.IsCompleted);
        Assert.Equal(3, _server.Requests.Count);

        _timeProvider.AdvanceSeconds(1);

        await search;

        Assert.Equal(4, _server.Requests.Count);
    }

    /// <summary>
    /// A server error is retried
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ServerErrorIsRetried()
    {
        _server.Respond(500, string.Empty);
        _server.Respond(200, FakeAniListServer.SearchResult);

        var search = SearchAsync();

        _timeProvider.Advance(await _timeProvider.WaitForDelayAsync());

        Assert.Equal(3, (await search).Count);
        Assert.Equal(2, _server.Requests.Count);
    }

    /// <summary>
    /// A server error that outlasts the retries is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PersistentServerErrorIsReported()
    {
        _server.Respond(500, string.Empty);

        var exception = await RunRetriesAsync(SearchAsync());

        Assert.Null(exception.RetryAfter);
        Assert.Equal(4, _server.Requests.Count);
    }

    /// <summary>
    /// An attempt without a response is given up and retried
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SlowAttemptIsRetried()
    {
        _server.HoldResponse();
        _server.Respond(200, FakeAniListServer.SearchResult);

        var search = SearchAsync();

        await _server.WaitForRequestAsync();

        _timeProvider.AdvanceSeconds(10);
        _timeProvider.Advance(await _timeProvider.WaitForDelayAsync());

        Assert.Equal(3, (await search).Count);
        Assert.Equal(2, _server.Requests.Count);
    }

    /// <summary>
    /// A failing connection is retried and then reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ConnectionFailureIsReported()
    {
        _server.Stop();

        var exception = await RunRetriesAsync(SearchAsync());

        Assert.Null(exception.RetryAfter);
        Assert.IsType<HttpRequestException>(exception.InnerException);
    }

    /// <summary>
    /// The cancellation by the caller is not reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellationByCallerPassesThrough()
    {
        _server.RespondTooManyRequests("30");

        var search = SearchAsync();

        await _timeProvider.WaitForDelayAsync(30);
        await _cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => search);

        Assert.Single(_server.Requests);
    }

    /// <summary>
    /// The timeout of the HTTP client is reported as a failure of AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ClientTimeoutIsReported()
    {
        _server.HoldResponse();

        await using (var services = CreateServices(client => client.Timeout = TimeSpan.FromMilliseconds(200)))
        {
            var client = services.GetRequiredService<AniListClient>();
            var exception = await Assert.ThrowsAsync<AniListException>(() => client.SearchAsync("query", TestContext.Current.CancellationToken));

            Assert.Null(exception.RetryAfter);
        }
    }

    /// <summary>
    /// Creates the services of the client
    /// </summary>
    /// <param name="configureClient">Additional configuration of the HTTP client</param>
    /// <returns>The services</returns>
    private ServiceProvider CreateServices(Action<HttpClient> configureClient)
    {
        var services = new ServiceCollection();

        services.AddSingleton<TimeProvider>(_timeProvider);
        services.AddTsundokuAniList();
        services.AddHttpClient<AniListClient>(configureClient);
        _server.ConfigureClient(services);

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Starts a search, which fails in real time if it waits for a clock no test advances
    /// </summary>
    /// <returns>The matches</returns>
    private Task<IReadOnlyList<AniListMediaResponse>> SearchAsync()
    {
        var search = _client.SearchAsync("query", _cancellation.Token);

        _searches.Add(search);

        return search.WaitAsync(TimeSpan.FromSeconds(SearchTimeoutSeconds));
    }

    /// <summary>
    /// Advances the clock over the backoff of all retries
    /// </summary>
    /// <param name="search">Running search</param>
    /// <returns>The failure of the search</returns>
    private async Task<AniListException> RunRetriesAsync(Task search)
    {
        for (var retry = 0; retry < AniListExtensions.MaxRetries; retry++)
        {
            _timeProvider.Advance(await _timeProvider.WaitForDelayAsync());
        }

        return await Assert.ThrowsAsync<AniListException>(() => search);
    }

    #endregion // Methods

    #region IAsyncDisposable

    /// <inheritdoc/>
    /// <remarks>
    /// Disposing the services waits for running requests on the controlled clock, so a failed test would never end if it left a search behind.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        await _cancellation.CancelAsync();
        await Task.WhenAny(Task.WhenAll(_searches));
        await _services.DisposeAsync();

        _cancellation.Dispose();
        _server.Dispose();
    }

    #endregion // IAsyncDisposable
}