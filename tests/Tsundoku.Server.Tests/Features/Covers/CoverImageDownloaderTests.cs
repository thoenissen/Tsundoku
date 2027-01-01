using System.Net;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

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

    /// <summary>
    /// URL of a cover at Open Library
    /// </summary>
    private const string OpenLibraryUrl = "https://covers.openlibrary.org/b/isbn/9783551756367-L.jpg";

    /// <summary>
    /// URL Open Library redirects to
    /// </summary>
    private const string ArchiveUrl = "https://archive.org/download/l_covers_0013/l_covers_0013_12.zip/0013122862-L.jpg";

    /// <summary>
    /// URL the archive redirects to; the host differs between the images
    /// </summary>
    private const string ArchiveHostUrl = "https://ia601909.us.archive.org/view_archive.php?archive=/31/items/l_covers_0013/l_covers_0013_12.zip&file=0013122862-L.jpg";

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
    /// A response without success, including a redirect to an unknown host, is a failed download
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
    /// The redirects of Open Library to the archive that keeps its covers are followed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RedirectToArchiveIsFollowed()
    {
        var data = CoverTestImages.CreateJpeg();

        RespondWithRedirects(data);

        var content = await DownloadAsync(OpenLibraryUrl);

        Assert.Equal(data, content.Data);
        Assert.Equal([OpenLibraryUrl, ArchiveUrl, ArchiveHostUrl], _server.Requests);
    }

    /// <summary>
    /// A relative redirect is resolved against the address that answered with it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RelativeRedirectIsFollowed()
    {
        var data = CoverTestImages.CreateJpeg();

        _server.RespondStatus(OpenLibraryUrl, HttpStatusCode.Redirect, "https://archive.org/download/a.jpg");
        _server.RespondStatus("https://archive.org/download/a.jpg", HttpStatusCode.Redirect, "/view/b.jpg");
        _server.Respond("https://archive.org/view/b.jpg", "image/jpeg", data);

        var content = await DownloadAsync(OpenLibraryUrl);

        Assert.Equal(data, content.Data);
    }

    /// <summary>
    /// A redirect to any other address is a failed download, and the address is not requested
    /// </summary>
    /// <param name="location">Target of the redirect</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("https://example.com/other.jpg")]
    [InlineData("http://archive.org/a.jpg")]
    [InlineData("https://archive.org:8443/a.jpg")]
    [InlineData("https://notarchive.org/a.jpg")]
    [InlineData("https://archive.org.example.com/a.jpg")]
    [InlineData("https://127.0.0.1/a.jpg")]
    public async Task RedirectToOtherAddressIsNotFollowed(string location)
    {
        _server.RespondStatus(CoverUrl, HttpStatusCode.Redirect, location);
        _server.Respond(location, "image/jpeg", CoverTestImages.CreateJpeg());

        await AssertFailureAsync(CoverImageError.DownloadFailed);

        Assert.Equal([CoverUrl], _server.Requests);
    }

    /// <summary>
    /// Endless redirects end as a failed download
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RedirectLoopEnds()
    {
        _server.RespondStatus(CoverUrl, HttpStatusCode.Redirect, ArchiveUrl);
        _server.RespondStatus(ArchiveUrl, HttpStatusCode.Redirect, ArchiveUrl);

        await AssertFailureAsync(CoverImageError.DownloadFailed);

        Assert.Equal([CoverUrl, ArchiveUrl, ArchiveUrl, ArchiveUrl], _server.Requests);
    }

    /// <summary>
    /// The timeout limits a download with all its redirects, not each of its requests
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Each request takes less time than the timeout, but the first two together take more.
    /// </remarks>
    [Fact]
    public async Task TimeoutIncludesRedirects()
    {
        var timeProvider = new FakeTimeProvider();

        RespondWithRedirects(CoverTestImages.CreateJpeg());

        _server.TakeTime(timeProvider, TimeSpan.FromSeconds(CoverExtensions.DownloadTimeoutSeconds * 0.6));

        await using (var services = CreateServices(timeProvider: timeProvider))
        {
            var downloader = services.GetRequiredService<CoverImageDownloader>();
            var exception = await Assert.ThrowsAsync<CoverImageException>(() => downloader.DownloadAsync(new Uri(OpenLibraryUrl), TestContext.Current.CancellationToken));

            Assert.Equal(CoverImageError.DownloadFailed, exception.Error);
            Assert.IsAssignableFrom<OperationCanceledException>(exception.InnerException);
        }

        Assert.Equal([OpenLibraryUrl, ArchiveUrl], _server.Requests);
    }

    /// <summary>
    /// The registered client does not follow redirects on its own, because it would follow them to any host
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
    /// <param name="timeProvider">Clock of the downloader, or <see langword="null"/> for the one of the system</param>
    /// <returns>The services</returns>
    private ServiceProvider CreateServices(TimeSpan? timeout = null, TimeProvider? timeProvider = null)
    {
        var services = new ServiceCollection();

        if (timeProvider != null)
        {
            services.AddSingleton(timeProvider);
        }

        services.AddTsundokuCovers();
        _server.ConfigureClient(services);

        if (timeout != null)
        {
            services.AddHttpClient<CoverImageDownloader>(client => client.Timeout = timeout.Value);
        }

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Lets Open Library answer with the redirects that lead to an image in the archive
    /// </summary>
    /// <param name="data">Image</param>
    private void RespondWithRedirects(byte[] data)
    {
        _server.RespondStatus(OpenLibraryUrl, HttpStatusCode.Redirect, ArchiveUrl);
        _server.RespondStatus(ArchiveUrl, HttpStatusCode.Redirect, ArchiveHostUrl);
        _server.Respond(ArchiveHostUrl, "image/jpeg", data);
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