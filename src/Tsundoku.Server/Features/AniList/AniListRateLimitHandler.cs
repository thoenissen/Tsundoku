using System.Net;
using System.Net.Http.Headers;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Holds back requests while AniList limits the rate
/// </summary>
/// <remarks>
/// The state is kept in <see cref="AniListRateLimiter"/>, because <see cref="IHttpClientFactory"/> recreates the handlers regularly.
/// </remarks>
public sealed class AniListRateLimitHandler : DelegatingHandler
{
    #region Fields

    /// <summary>
    /// State of the rate limit
    /// </summary>
    private readonly AniListRateLimiter _rateLimiter;

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListRateLimitHandler"/> class
    /// </summary>
    /// <param name="rateLimiter">State of the rate limit</param>
    /// <param name="timeProvider">Time provider</param>
    public AniListRateLimitHandler(AniListRateLimiter rateLimiter, TimeProvider timeProvider)
    {
        _rateLimiter = rateLimiter;
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates the response of a request that cannot wait until the rate limit ends
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="blockedUntil">Time at which the rate limit ends</param>
    /// <returns>The response, which looks like one of AniList</returns>
    private static HttpResponseMessage CreateTooManyRequestsResponse(HttpRequestMessage request, DateTimeOffset blockedUntil)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                       {
                           RequestMessage = request
                       };

        response.Headers.RetryAfter = new RetryConditionHeaderValue(blockedUntil);

        return response;
    }

    #endregion // Methods

    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        while (true)
        {
            var blockedUntil = _rateLimiter.BlockedUntil;
            var delay = blockedUntil - _timeProvider.GetUtcNow();

            if (delay <= TimeSpan.Zero)
            {
                break;
            }

            if (_rateLimiter.CanWait(request, delay) == false)
            {
                return CreateTooManyRequestsResponse(request, blockedUntil);
            }

            await Task.Delay(delay, _timeProvider, cancellationToken);
        }

        var response = await base.SendAsync(request, cancellationToken);

        _rateLimiter.Update(response);

        return response;
    }

    #endregion // HttpMessageHandler
}