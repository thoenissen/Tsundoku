using System.Net;

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;

using Polly;
using Polly.Retry;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Extension methods to register the AniList clients and the account linking
/// </summary>
public static class AniListExtensions
{
    #region Constants

    /// <summary>
    /// URL of the GraphQL API
    /// </summary>
    public const string BaseAddress = "https://graphql.anilist.co";

    /// <summary>
    /// Maximum size of a response in bytes
    /// </summary>
    public const int MaxResponseSize = 1024 * 1024;

    /// <summary>
    /// Maximum number of retries of a request
    /// </summary>
    public const int MaxRetries = 3;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Timeout of a single attempt
    /// </summary>
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Timeout of a request including retries and waiting for the rate limit
    /// </summary>
    public static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(90);

    /// <summary>
    /// Timeout of the client
    /// </summary>
    /// <remarks>
    /// Reading the body happens outside the handlers and is only covered by this timeout, so it is longer than <see cref="TotalTimeout"/>.
    /// </remarks>
    public static readonly TimeSpan ClientTimeout = TimeSpan.FromSeconds(100);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Registers <see cref="AniListClient"/> with its rate limit handling and resilience pipeline, and the services linking the accounts of the users
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    /// <remarks>
    /// The handlers are registered from the outside in. The timeout of an attempt is the innermost one, so waiting for the rate limit does not count as a slow attempt.
    /// <see cref="AniListOAuthClient"/> uses none of them: a code can be redeemed only once, and the rate limit belongs to the GraphQL API.
    /// </remarks>
    public static IServiceCollection AddTsundokuAniList(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AniListRateLimiter>();
        services.AddTransient<AniListRateLimitHandler>();

        var client = services.AddHttpClient<AniListClient>(client =>
                                                           {
                                                               client.BaseAddress = new Uri(BaseAddress);
                                                               client.Timeout = ClientTimeout;
                                                               client.MaxResponseContentBufferSize = MaxResponseSize;
                                                           })
                             .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                                                                       {
                                                                           AllowAutoRedirect = false
                                                                       });

        client.AddResilienceHandler("retry", ConfigureRetry);
        client.AddHttpMessageHandler<AniListRateLimitHandler>();
        client.AddResilienceHandler("attempt", ConfigureAttempt);

        services.AddHttpClient<AniListOAuthClient>(oauthClient =>
                                                   {
                                                       oauthClient.BaseAddress = new Uri(AniListOAuthClient.BaseAddress);
                                                       oauthClient.Timeout = AniListOAuthClient.RequestTimeout;
                                                       oauthClient.MaxResponseContentBufferSize = MaxResponseSize;
                                                   })
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                                                          {
                                                              AllowAutoRedirect = false
                                                          });

        services.AddSingleton<AniListLinkStateProtector>();
        services.AddScoped<AniListLinkService>();

        return services;
    }

    /// <summary>
    /// Configures the total timeout and the retries
    /// </summary>
    /// <param name="builder">Builder of the pipeline</param>
    /// <param name="context">Context providing the services</param>
    /// <remarks>
    /// Every request is a read-only query, so retrying is safe although the requests use <c>POST</c>.
    /// </remarks>
    private static void ConfigureRetry(ResiliencePipelineBuilder<HttpResponseMessage> builder, ResilienceHandlerContext context)
    {
        var rateLimiter = context.ServiceProvider.GetRequiredService<AniListRateLimiter>();

        builder.TimeProvider = context.ServiceProvider.GetRequiredService<TimeProvider>();

        builder.AddTimeout(TotalTimeout)
               .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
                         {
                             MaxRetryAttempts = MaxRetries,
                             BackoffType = DelayBackoffType.Exponential,
                             Delay = TimeSpan.FromSeconds(1),
                             UseJitter = true,
                             ShouldHandle = arguments => ValueTask.FromResult(ShouldRetry(rateLimiter, arguments)),
                             DelayGenerator = arguments => ValueTask.FromResult(GetIndicatedDelay(rateLimiter, arguments.Outcome.Result))
                         });
    }

    /// <summary>
    /// Configures the timeout of a single attempt
    /// </summary>
    /// <param name="builder">Builder of the pipeline</param>
    /// <param name="context">Context providing the services</param>
    private static void ConfigureAttempt(ResiliencePipelineBuilder<HttpResponseMessage> builder, ResilienceHandlerContext context)
    {
        builder.TimeProvider = context.ServiceProvider.GetRequiredService<TimeProvider>();

        builder.AddTimeout(AttemptTimeout);
    }

    /// <summary>
    /// Checks whether an attempt is retried
    /// </summary>
    /// <param name="rateLimiter">State of the rate limit</param>
    /// <param name="arguments">Outcome of the attempt</param>
    /// <returns><see langword="true"/> if the failure is transient and an indicated delay fits into the remaining time of the request</returns>
    private static bool ShouldRetry(AniListRateLimiter rateLimiter, RetryPredicateArguments<HttpResponseMessage> arguments)
    {
        if (HttpClientResiliencePredicates.IsTransient(arguments.Outcome) == false)
        {
            return false;
        }

        var delay = GetIndicatedDelay(rateLimiter, arguments.Outcome.Result);

        return delay == null
               || (arguments.Context.GetRequestMessage() is { } request
                   && rateLimiter.CanWait(request, delay.Value));
    }

    /// <summary>
    /// Gets the delay indicated by a response
    /// </summary>
    /// <param name="rateLimiter">State of the rate limit</param>
    /// <param name="response">Response, or <see langword="null"/> if the attempt failed without one</param>
    /// <returns>The delay, or <see langword="null"/> if the request was not rejected because of the rate limit</returns>
    private static TimeSpan? GetIndicatedDelay(AniListRateLimiter rateLimiter, HttpResponseMessage? response)
    {
        return response?.StatusCode == HttpStatusCode.TooManyRequests
                   ? rateLimiter.GetRetryDelay(response)
                   : null;
    }

    #endregion // Methods
}