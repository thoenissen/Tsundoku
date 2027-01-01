using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Client.Features.Metadata;

/// <summary>
/// Result of a metadata lookup
/// </summary>
public sealed class IsbnLookupResult
{
    #region Properties

    /// <summary>
    /// Outcome of the lookup
    /// </summary>
    public required IsbnLookupStatus Status { get; init; }

    /// <summary>
    /// Metadata, which is only set if <see cref="Status"/> is <see cref="IsbnLookupStatus.Found"/>
    /// </summary>
    public IsbnMetadataResponse? Metadata { get; init; }

    #endregion // Properties
}