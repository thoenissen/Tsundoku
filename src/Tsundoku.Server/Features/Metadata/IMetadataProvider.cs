using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Source that is asked for the metadata of an ISBN
/// </summary>
/// <remarks>
/// A provider does not handle its failures. They leave it as exceptions, which <see cref="MetadataProviderChain"/> handles for all providers.
/// </remarks>
public interface IMetadataProvider
{
    #region Properties

    /// <summary>
    /// Source the provider asks
    /// </summary>
    MetadataSource Source { get; }

    /// <summary>
    /// Whether the covers of the source are large enough to be preferred over the cover of another source
    /// </summary>
    bool HasLargeCovers { get; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Asks the source for the metadata of an ISBN
    /// </summary>
    /// <param name="isbn">Valid ISBN-13 without separators</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The metadata, or <see langword="null"/> if the source does not know the ISBN</returns>
    Task<IsbnMetadataResponse?> FindAsync(string isbn, CancellationToken cancellationToken);

    #endregion // Methods
}