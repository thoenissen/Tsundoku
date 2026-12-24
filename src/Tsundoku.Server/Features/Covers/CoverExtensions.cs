using Tsundoku.Shared.Features.Covers;

namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Extension methods to register the storage of cover images
/// </summary>
public static class CoverExtensions
{
    #region Constants

    /// <summary>
    /// Maximum size of a cover image in bytes
    /// </summary>
    public const int MaxImageSize = CoverLimits.MaxImageSize;

    /// <summary>
    /// Timeout of a download including the body
    /// </summary>
    public const int DownloadTimeoutSeconds = 30;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Registers the services storing, downloading and caching cover images
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    /// <remarks>
    /// Redirects are not followed, so an image is only loaded from the host its URL names, and the size of the response is limited.
    /// </remarks>
    public static IServiceCollection AddTsundokuCovers(this IServiceCollection services)
    {
        services.AddSingleton(_ => new CoverImageCache(CoverImageCache.DefaultSizeLimit));
        services.AddScoped<CoverImageService>();
        services.AddHttpClient<CoverImageDownloader>(client =>
                                                     {
                                                         client.Timeout = TimeSpan.FromSeconds(DownloadTimeoutSeconds);
                                                         client.MaxResponseContentBufferSize = MaxImageSize;
                                                     })
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                                                          {
                                                              AllowAutoRedirect = false
                                                          });

        return services;
    }

    #endregion // Methods
}