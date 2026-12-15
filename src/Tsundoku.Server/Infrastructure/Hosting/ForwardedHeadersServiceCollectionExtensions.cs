using Microsoft.AspNetCore.HttpOverrides;

namespace Tsundoku.Server.Infrastructure.Hosting;

/// <summary>
/// Extension methods of <see cref="IServiceCollection"/> to configure the forwarded headers of the reverse proxy
/// </summary>
public static class ForwardedHeadersServiceCollectionExtensions
{
    #region Methods

    /// <summary>
    /// Trusts the <c>X-Forwarded-For</c>, <c>X-Forwarded-Proto</c> and <c>X-Forwarded-Host</c> headers of any proxy
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    /// <remarks>
    /// TLS is terminated by a reverse proxy and the container is expected to be reachable only through it,
    /// so the headers are trusted regardless of the address of the proxy.
    /// </remarks>
    public static IServiceCollection AddTsundokuForwardedHeaders(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
                                                    {
                                                        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                                                                                   | ForwardedHeaders.XForwardedProto
                                                                                   | ForwardedHeaders.XForwardedHost;
                                                        options.KnownIPNetworks.Clear();
                                                        options.KnownProxies.Clear();
                                                    });

        return services;
    }

    #endregion // Methods
}