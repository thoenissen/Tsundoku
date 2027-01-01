using System.Net;

namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Downloads cover images through the <see cref="CoverImageCache"/>
/// </summary>
/// <remarks>
/// <para>
/// The URLs must come from the providers the server itself queries, never from a client. Otherwise a client could let the
/// server send requests to hosts only the server can reach.
/// </para>
/// <para>
/// For the same reason, a redirect is only followed to the Internet Archive, which keeps the covers of Open Library. Any other
/// redirect is a failed download.
/// </para>
/// </remarks>
public sealed class CoverImageDownloader
{
    #region Constants

    /// <summary>
    /// Maximum number of redirects followed for one image
    /// </summary>
    private const int MaxRedirects = 3;

    /// <summary>
    /// Host redirects may lead to, including its subdomains
    /// </summary>
    private const string RedirectHost = "archive.org";

    #endregion // Constants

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
    /// Clock measuring the time of a download
    /// </summary>
    private readonly TimeProvider _timeProvider;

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
    /// <param name="timeProvider">Clock measuring the time of a download</param>
    /// <param name="logger">Logger of the downloader</param>
    public CoverImageDownloader(HttpClient client, CoverImageCache cache, TimeProvider timeProvider, ILogger<CoverImageDownloader> logger)
    {
        _client = client;
        _cache = cache;
        _timeProvider = timeProvider;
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
    /// Gets the target of a redirect
    /// </summary>
    /// <param name="url">URL that was requested</param>
    /// <param name="response">Response</param>
    /// <returns>The target, or <see langword="null"/> if the response is no redirect</returns>
    /// <exception cref="CoverImageException">The redirect leads to an address that must not be requested</exception>
    private static Uri? GetRedirectTarget(Uri url, HttpResponseMessage response)
    {
        var isRedirect = response.StatusCode is HttpStatusCode.MovedPermanently
                                             or HttpStatusCode.Found
                                             or HttpStatusCode.SeeOther
                                             or HttpStatusCode.TemporaryRedirect
                                             or HttpStatusCode.PermanentRedirect;

        if (isRedirect == false
            || response.Headers.Location is not { } location)
        {
            return null;
        }

        if (Uri.TryCreate(url, location, out var target) == false
            || IsAllowedRedirectTarget(target) == false)
        {
            throw new CoverImageException(CoverImageError.DownloadFailed, $"The redirect to {location} is not allowed.");
        }

        return target;
    }

    /// <summary>
    /// Checks whether a redirect to an address may be followed
    /// </summary>
    /// <param name="target">Target of the redirect</param>
    /// <returns><see langword="true"/> if it is an <c>https</c> address of <see cref="RedirectHost"/> or a subdomain with the default port</returns>
    private static bool IsAllowedRedirectTarget(Uri target)
    {
        return target.Scheme == Uri.UriSchemeHttps
               && target.IsDefaultPort
               && (string.Equals(target.Host, RedirectHost, StringComparison.Ordinal)
                   || target.Host.EndsWith($".{RedirectHost}", StringComparison.Ordinal));
    }

    /// <summary>
    /// Reads and validates the image of the final response
    /// </summary>
    /// <param name="response">Response that is no redirect</param>
    /// <param name="cancellationToken">Token that ends the download</param>
    /// <returns>The image</returns>
    /// <exception cref="CoverImageException">The response reports a failure or is no valid cover image</exception>
    private static async Task<CoverImageContent> ReadImageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode == false)
        {
            throw new CoverImageException(CoverImageError.DownloadFailed, $"The server answered with status code {(int)response.StatusCode}.");
        }

        return CoverImageContent.Create(response.Content.Headers.ContentType?.MediaType,
                                        await response.Content.ReadAsByteArrayAsync(cancellationToken));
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
    /// <remarks>
    /// The timeout of the client applies to each request, so a token limits the download with all its redirects to the same time.
    /// </remarks>
    private async Task<CoverImageContent> RequestAsync(Uri url)
    {
        try
        {
            using (var timeout = new CancellationTokenSource(_client.Timeout, _timeProvider))
            {
                var requestUrl = url;

                for (var redirects = 0; redirects <= MaxRedirects; redirects++)
                {
                    using (var response = await _client.GetAsync(requestUrl, timeout.Token))
                    {
                        var target = GetRedirectTarget(requestUrl, response);

                        if (target == null)
                        {
                            return await ReadImageAsync(response, timeout.Token);
                        }

                        requestUrl = target;
                    }
                }
            }

            throw new CoverImageException(CoverImageError.DownloadFailed, "The server redirected too often.");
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