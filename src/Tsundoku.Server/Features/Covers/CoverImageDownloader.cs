namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Downloads cover images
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
    /// Logger of the downloader
    /// </summary>
    private readonly ILogger<CoverImageDownloader> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverImageDownloader"/> class
    /// </summary>
    /// <param name="client">HTTP client</param>
    /// <param name="logger">Logger of the downloader</param>
    public CoverImageDownloader(HttpClient client, ILogger<CoverImageDownloader> logger)
    {
        _client = client;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Downloads and validates an image
    /// </summary>
    /// <param name="url">Absolute <c>https</c> URL of the image</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The image</returns>
    /// <exception cref="ArgumentException">The URL is relative or does not use <c>https</c></exception>
    /// <exception cref="CoverImageException">The download failed, or the response is no valid cover image</exception>
    public async Task<CoverImageContent> DownloadAsync(Uri url, CancellationToken cancellationToken)
    {
        if (url.IsAbsoluteUri == false
            || url.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The URL has to be absolute and use https.", nameof(url));
        }

        try
        {
            return await RequestAsync(url, cancellationToken);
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
    /// <param name="cancellationToken">Token of the caller, whose cancellation is not a failed download</param>
    /// <returns>The image</returns>
    /// <exception cref="CoverImageException">The download failed, or the response is no valid cover image</exception>
    private async Task<CoverImageContent> RequestAsync(Uri url, CancellationToken cancellationToken)
    {
        try
        {
            using (var response = await _client.GetAsync(url, cancellationToken))
            {
                if (response.IsSuccessStatusCode == false)
                {
                    throw new CoverImageException(CoverImageError.DownloadFailed, $"The server answered with status code {(int)response.StatusCode}.");
                }

                return CoverImageContent.Create(response.Content.Headers.ContentType?.MediaType,
                                                await response.Content.ReadAsByteArrayAsync(cancellationToken));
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
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested == false)
        {
            throw new CoverImageException(CoverImageError.DownloadFailed, "The request timed out.", exception);
        }
    }

    #endregion // Methods
}