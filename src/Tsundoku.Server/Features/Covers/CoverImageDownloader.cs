namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Downloads cover images through the <see cref="CoverImageCache"/>
/// </summary>
/// <remarks>
/// The URLs must come from the providers the server itself queries, never from a client. Otherwise a client could let the
/// server send requests to hosts only the server can reach.
/// </remarks>
public sealed class CoverImageDownloader
{
    #region Fields

    /// <summary>
    /// HTTP client
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Cache of the downloaded images
    /// </summary>
    private readonly CoverImageCache _cache;

    /// <summary>
    /// Logger of the downloader
    /// </summary>
    private readonly ILogger<CoverImageDownloader> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverImageDownloader"/> class
    /// </summary>
    /// <param name="client">HTTP client</param>
    /// <param name="cache">Cache of the downloaded images</param>
    /// <param name="logger">Logger of the downloader</param>
    public CoverImageDownloader(HttpClient client, CoverImageCache cache, ILogger<CoverImageDownloader> logger)
    {
        _client = client;
        _cache = cache;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets an image from the cache or downloads and validates it
    /// </summary>
    /// <param name="url">Absolute <c>https</c> URL of the image</param>
    /// <param name="cancellationToken">Token to stop waiting; a running download continues, because other callers can wait for it as well</param>
    /// <returns>The image</returns>
    /// <exception cref="ArgumentException">The URL is relative or does not use <c>https</c></exception>
    /// <exception cref="CoverImageException">The download failed, or the response is no valid cover image</exception>
    public Task<CoverImageContent> DownloadAsync(Uri url, CancellationToken cancellationToken)
    {
        if (url.IsAbsoluteUri == false
            || url.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The URL has to be absolute and use https.", nameof(url));
        }

        return _cache.GetOrDownloadAsync(url, () => RequestAndLogAsync(url), cancellationToken);
    }

    /// <summary>
    /// Requests and validates an image and logs a failure
    /// </summary>
    /// <param name="url">URL of the image</param>
    /// <returns>The image</returns>
    /// <exception cref="CoverImageException">The download failed, or the response is no valid cover image</exception>
    private async Task<CoverImageContent> RequestAndLogAsync(Uri url)
    {
        try
        {
            return await RequestAsync(url);
        }
        catch (CoverImageException exception)
        {
            _logger.LogWarning(exception, "The cover {Url} cannot be used.", url);

            throw;
        }
    }

    /// <summary>
    /// Requests and validates an image
    /// </summary>
    /// <param name="url">URL of the image</param>
    /// <returns>The image</returns>
    /// <exception cref="CoverImageException">The download failed, or the response is no valid cover image</exception>
    private async Task<CoverImageContent> RequestAsync(Uri url)
    {
        try
        {
            using (var response = await _client.GetAsync(url))
            {
                if (response.IsSuccessStatusCode == false)
                {
                    throw new CoverImageException(CoverImageError.DownloadFailed, $"The server answered with status code {(int)response.StatusCode}.");
                }

                return CoverImageContent.Create(response.Content.Headers.ContentType?.MediaType,
                                                await response.Content.ReadAsByteArrayAsync());
            }
        }
        catch (HttpRequestException exception) when (exception.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new CoverImageException(CoverImageError.TooLarge, "The image is too large.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new CoverImageException(CoverImageError.DownloadFailed, "The request failed.", exception);
        }
        catch (OperationCanceledException exception)
        {
            throw new CoverImageException(CoverImageError.DownloadFailed, "The request timed out.", exception);
        }
    }

    #endregion // Methods
}