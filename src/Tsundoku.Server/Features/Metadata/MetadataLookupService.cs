namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Looks up the metadata of an ISBN in the cache and, if they are not cached, at the providers
/// </summary>
public sealed class MetadataLookupService
{
    #region Fields

    /// <summary>
    /// Time for which a result is cached
    /// </summary>
    public static readonly TimeSpan CacheLifetime = TimeSpan.FromDays(30);

    /// <summary>
    /// Cache
    /// </summary>
    private readonly MetadataCache _cache;

    /// <summary>
    /// Providers
    /// </summary>
    private readonly MetadataProviderChain _providers;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataLookupService"/> class
    /// </summary>
    /// <param name="cache">Cache</param>
    /// <param name="providers">Providers</param>
    public MetadataLookupService(MetadataCache cache, MetadataProviderChain providers)
    {
        _cache = cache;
        _providers = providers;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Looks up the metadata of an ISBN
    /// </summary>
    /// <param name="isbn">Valid ISBN-13 without separators</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The metadata, and whether another lookup can return a better result because a provider has failed</returns>
    /// <remarks>
    /// Only a result without a failure is cached. After a failure a better source may know the book, or the failed one its missing cover, as
    /// soon as it is available again, and an unknown ISBN may belong to a volume the sources add later.
    /// </remarks>
    public async Task<MetadataLookupResult> FindAsync(string isbn, CancellationToken cancellationToken)
    {
        if (await _cache.FindAsync(isbn, cancellationToken) is { } cached)
        {
            return new MetadataLookupResult
                   {
                       Metadata = cached
                   };
        }

        var result = await _providers.FindAsync(isbn, cancellationToken);

        if (result.Metadata != null
            && result.HasFailures == false)
        {
            await _cache.StoreAsync(result.Metadata, CacheLifetime, cancellationToken);
        }

        return result;
    }

    #endregion // Methods
}