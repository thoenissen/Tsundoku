using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Tests how <see cref="CoverImageCache"/> shares and keeps downloads
/// </summary>
public sealed class CoverImageCacheTests
{
    #region Fields

    /// <summary>
    /// URL of the cover
    /// </summary>
    private static readonly Uri _url = new("https://example.com/cover.jpg");

    /// <summary>
    /// Downloaded image
    /// </summary>
    private readonly CoverImageContent _content = CoverImageContent.Create("image/jpeg", CoverTestImages.CreateJpeg());

    /// <summary>
    /// Ends the download
    /// </summary>
    private readonly TaskCompletionSource<CoverImageContent> _download = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Number of started downloads
    /// </summary>
    private int _downloadCount;

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Simultaneous requests for a cover share one download, and later ones use its result
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SimultaneousRequestsShareDownload()
    {
        using (var cache = new CoverImageCache(CoverImageCache.DefaultSizeLimit))
        {
            var first = cache.GetOrDownloadAsync(_url, DownloadAsync, TestContext.Current.CancellationToken);
            var second = cache.GetOrDownloadAsync(_url, DownloadAsync, TestContext.Current.CancellationToken);

            _download.SetResult(_content);

            Assert.Same(_content, await first);
            Assert.Same(_content, await second);
            Assert.Same(_content, await cache.GetOrDownloadAsync(_url, DownloadAsync, TestContext.Current.CancellationToken));
        }

        Assert.Equal(1, _downloadCount);
    }

    /// <summary>
    /// The request that started a download can be cancelled without affecting the others
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancelledRequestDoesNotAffectOthers()
    {
        using (var cache = new CoverImageCache(CoverImageCache.DefaultSizeLimit))
        {
            using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
            {
                var first = cache.GetOrDownloadAsync(_url, DownloadAsync, cancellation.Token);
                var second = cache.GetOrDownloadAsync(_url, DownloadAsync, TestContext.Current.CancellationToken);

                await cancellation.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);

                _download.SetResult(_content);

                Assert.Same(_content, await second);
            }
        }

        Assert.Equal(1, _downloadCount);
    }

    /// <summary>
    /// A failed download is not kept, so the next request tries again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailureIsNotCached()
    {
        using (var cache = new CoverImageCache(CoverImageCache.DefaultSizeLimit))
        {
            await Assert.ThrowsAsync<CoverImageException>(() => cache.GetOrDownloadAsync(_url,
                                                                                         () => Task.FromException<CoverImageContent>(new CoverImageException(CoverImageError.DownloadFailed, "Failure")),
                                                                                         TestContext.Current.CancellationToken));

            _download.SetResult(_content);

            Assert.Same(_content, await cache.GetOrDownloadAsync(_url, DownloadAsync, TestContext.Current.CancellationToken));
        }

        Assert.Equal(1, _downloadCount);
    }

    /// <summary>
    /// An image that does not fit into the cache is returned, but not kept
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SizeIsLimited()
    {
        _download.SetResult(_content);

        using (var cache = new CoverImageCache(_content.Data.Length - 1))
        {
            Assert.Same(_content, await cache.GetOrDownloadAsync(_url, DownloadAsync, TestContext.Current.CancellationToken));
            Assert.Same(_content, await cache.GetOrDownloadAsync(_url, DownloadAsync, TestContext.Current.CancellationToken));
        }

        Assert.Equal(2, _downloadCount);
    }

    /// <summary>
    /// Counts a download and waits until the test ends it
    /// </summary>
    /// <returns>The image</returns>
    private Task<CoverImageContent> DownloadAsync()
    {
        Interlocked.Increment(ref _downloadCount);

        return _download.Task;
    }

    #endregion // Methods
}