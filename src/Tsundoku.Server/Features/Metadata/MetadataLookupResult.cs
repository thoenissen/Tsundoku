using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Result of a metadata lookup
/// </summary>
public sealed class MetadataLookupResult
{
    #region Properties

    /// <summary>
    /// Metadata, or <see langword="null"/> if no provider returned any
    /// </summary>
    public IsbnMetadataResponse? Metadata { get; init; }

    /// <summary>
    /// Whether a provider has failed, so that another lookup can return a better result
    /// </summary>
    /// <remarks>
    /// This is the case if the provider was asked before the one that returned the metadata, or during the search for a large cover if none was found.
    /// </remarks>
    public bool HasFailures { get; init; }

    #endregion // Properties
}