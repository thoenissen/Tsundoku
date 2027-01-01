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
    /// Whether a provider asked during the lookup has failed, so that another lookup can return a better result
    /// </summary>
    public bool HasFailures { get; init; }

    #endregion // Properties
}