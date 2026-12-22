using System.Collections.Concurrent;

using Microsoft.Extensions.Caching.Memory;

namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Keeps downloaded cover images in memory, so that a cover is not downloaded again while it is still cached
/// </summary>
/// <remarks>
/// The cache is limited by the size of the images. It uses its own <see cref="MemoryCache"/>, because a size limit of the
/// shared one would apply to all its users.
/// </remarks>
public sealed class CoverImageCache : IDisposable
{
    #region Constants

    /// <summary>
    /// Size limit of the application's cache in bytes
    /// </summary>
    public const long DefaultSizeLimit = 50 * 1024 * 1024;

    /// <summary>
    /// Share of the cache that is freed when it is full
    /// </summary>
    private const double CompactionPercentage = 0.25;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Downloaded images by URL
    /// </summary>
    private readonly MemoryCache _images;

    /// <summary>
    /// Running downloads by URL
    /// </summary>
    private readonly ConcurrentDictionary<Uri, Lazy<Task<CoverImageContent>>> _downloads = new();

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverImageCache"/> class
    /// </summary>
    /// <param name="sizeLimit">Maximum size of all cached images in bytes</param>
    public CoverImageCache(long sizeLimit)
    {
        _images = new MemoryCache(new MemoryCacheOptions
                                  {
                                      SizeLimit = sizeLimit,
                                      CompactionPercentage = CompactionPercentage
                                  });
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets an image from the cache or downloads it
    /// </summary>
    /// <param name="url">URL of the image</param>
    /// <param name="download">Downloads the image; the result is shared by all simultaneous callers, so it must not depend on the token of one of them</param>
    /// <param name="cancellationToken">Token to stop waiting; the download continues for the other callers</param>
    /// <returns>The image</returns>
    /// <remarks>
    /// A failed download is reported to all callers waiting for it, but not kept. An image that does not fit into the cache is
    /// returned without being kept.
    /// </remarks>
    public async Task<CoverImageContent> GetOrDownloadAsync(Uri url, Func<Task<CoverImageContent>> download, CancellationToken cancellationToken)
    {
        if (_images.TryGetValue(url, out CoverImageContent? image)
            && image != null)
        {
            return image;
        }

        var running = _downloads.GetOrAdd(url, _ => new Lazy<Task<CoverImageContent>>(() => DownloadAsync(url, download)));

        return await running.Value.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Downloads an image and keeps it
    /// </summary>
    /// <param name="url">URL of the image</param>
    /// <param name="download">Downloads the image</param>
    /// <returns>The image</returns>
    /// <remarks>
    /// A previous download can end between the caller's look into the cache and the start of this one, so the cache is checked
    /// again. For the same reason the image is kept before the download is removed.
    /// </remarks>
    private async Task<CoverImageContent> DownloadAsync(Uri url, Func<Task<CoverImageContent>> download)
    {
        try
        {
            if (_images.TryGetValue(url, out CoverImageContent? image)
                && image != null)
            {
                return image;
            }

            image = await download();

            _images.Set(url,
                        image,
                        new MemoryCacheEntryOptions
                        {
                            Size = image.Data.Length
                        });

            return image;
        }
        finally
        {
            _downloads.TryRemove(url, out _);
        }
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _images.Dispose();
    }

    #endregion // IDisposable
}