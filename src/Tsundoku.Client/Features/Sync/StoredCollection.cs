using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Collection stored on the device
/// </summary>
public sealed class StoredCollection
{
    #region Properties

    /// <summary>
    /// Entities and their cursor in the shape of a complete change feed
    /// </summary>
    public required SyncChangesResponse Changes { get; init; }

    /// <summary>
    /// Format the entities were saved with (see <see cref="LocalStore"/>)
    /// </summary>
    public required string Format { get; init; }

    #endregion // Properties
}