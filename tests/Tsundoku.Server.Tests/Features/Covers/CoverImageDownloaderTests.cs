using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Tests the downloads of <see cref="CoverImageDownloader"/>
/// </summary>
public sealed class CoverImageDownloaderTests : IDisposable
{
    #region Constants

    /// <summary>
    /// URL of the cover
    /// </summary>
    private const string CoverUrl = "https://example.com/cover.jpg";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Stubbed server of the cover
    /// </summary>
    private readonly FakeCoverServer _server = new();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// An image is downloaded with its content and media type
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ImageIsDownloaded()
    {
        var data = CoverTestImages.CreatePng();

        _server.Respond(CoverUrl, "image/png", data);

        var content = await DownloadAsync(CoverUrl);

        Assert.Equal("image/png", content.ContentType);
        Assert.Equal(data, content.Data);
        Assert.Equal([CoverUrl], _server.Requests);
    }

    /// <summary>
    /// The client stops reading an oversized image at the limit, whether or not the response declares its length
    /// </summary>
    /// <param name="sendLength">Whether the response declares its length</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OversizedImageIsRejected(bool sendLength)
    {
        _server.Respond(CoverUrl, "image/jpeg", CoverTestImages.CreateJpeg(CoverExtensions.MaxImageSize + 1), sendLength);

        var exception = await AssertFailureAsync(CoverImageError.TooLarge);

        // Without the limit of the client, the validation would reject the image only after it was read completely.
        var limitException = Assert.IsType<HttpRequestException>(exception.InnerException);

        Assert.Equal(HttpRequestError.ConfigurationLimitExceeded, limitException.HttpRequestError);
    }

    /// <summary>
    /// A response that is no image of an allowed type is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherTypeIsRejected()
    {
        _server.Respond(CoverUrl, "text/html", CoverTestImages.CreateJpeg());

        await AssertFailureAsync(CoverImageError.InvalidContentType);
    }

    /// <summary>
    /// A response without success, including a redirect, is a failed download
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="location">Target of the redirect</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, null)]
    [InlineData(HttpStatusCode.Redirect, "https://example.com/other.jpg")]
    public async Task UnsuccessfulResponseIsReported(HttpStatusCode statusCode, string? location)
    {
        _server.RespondStatus(CoverUrl, statusCode, location);

        await AssertFailureAsync(CoverImageError.DownloadFailed);

        Assert.Single(_server.Requests);
    }

    /// <summary>
    /// The registered client does not follow redirects
    /// </summary>
    /// <remarks>
    /// The stubbed server replaces the handler that would follow a redirect, so this test inspects the registered one.
    /// </remarks>
    [Fact]
    public void RedirectIsNotFollowed()
    {
        var services = new ServiceCollection();

        services.AddTsundokuCovers();

        using (var provider = services.BuildServiceProvider())
        {
            var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>()
                                  .CreateHandler(nameof(CoverImageDownloader));

            while (handler is DelegatingHandler { InnerHandler: { } innerHandler })
            {
                handler = innerHandler;
            }

            Assert.False(Assert.IsType<SocketsHttpHandler>(handler).AllowAutoRedirect);
        }
    }

    /// <summary>
    /// A connection failure is a failed download
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ConnectionFailureIsReported()
    {
        _server.FailConnection(CoverUrl);

        await AssertFailureAsync(CoverImageError.DownloadFailed);
    }

    /// <summary>
    /// A server that does not answer in time is a failed download
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TimeoutIsReported()
    {
        _server.HoldResponses();

        await using (var services = CreateServices(TimeSpan.FromMilliseconds(50)))
        {
            var downloader = services.GetRequiredService<CoverImageDownloader>();
            var exception = await Assert.ThrowsAsync<CoverImageException>(() => downloader.DownloadAsync(new Uri(CoverUrl), TestContext.Current.CancellationToken));

            Assert.Equal(CoverImageError.DownloadFailed, exception.Error);
        }
    }

    /// <summary>
    /// A cancellation by the caller is not reported as a failed download
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellationPassesThrough()
    {
        _server.HoldResponses();

        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            await using (var services = CreateServices())
            {
                var download = services.GetRequiredService<CoverImageDownloader>()
                                       .DownloadAsync(new Uri(CoverUrl), cancellation.Token);

                await _server.WaitForRequestAsync();
                await cancellation.CancelAsync();

                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);
            }
        }
    }

    /// <summary>
    /// Only absolute <c>https</c> URLs are requested
    /// </summary>
    /// <param name="url">URL</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("http://example.com/cover.jpg")]
    [InlineData("cover.jpg")]
    public async Task OtherUrlIsRefused(string url)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => DownloadAsync(url));

        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// Creates the services of the downloader
    /// </summary>
    /// <param name="timeout">Timeout of a download, or <see langword="null"/> for the default</param>
    /// <returns>The services</returns>
    private ServiceProvider CreateServices(TimeSpan? timeout = null)
    {
        var services = new ServiceCollection();

        services.AddTsundokuCovers();
        _server.ConfigureClient(services);

        if (timeout != null)
        {
            services.AddHttpClient<CoverImageDownloader>(client => client.Timeout = timeout.Value);
        }

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Downloads a cover
    /// </summary>
    /// <param name="url">URL</param>
    /// <returns>The image</returns>
    private async Task<CoverImageContent> DownloadAsync(string url)
    {
        await using (var services = CreateServices())
        {
            return await services.GetRequiredService<CoverImageDownloader>()
                                 .DownloadAsync(new Uri(url, UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Checks that the download of the cover fails
    /// </summary>
    /// <param name="error">Expected error</param>
    /// <returns>The reported failure</returns>
    private async Task<CoverImageException> AssertFailureAsync(CoverImageError error)
    {
        var exception = await Assert.ThrowsAsync<CoverImageException>(() => DownloadAsync(CoverUrl));

        Assert.Equal(error, exception.Error);

        return exception;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.Dispose();
    }

    #endregion // IDisposable
}