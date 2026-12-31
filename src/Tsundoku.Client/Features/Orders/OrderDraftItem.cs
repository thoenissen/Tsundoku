using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Volume chosen for a new or an existing order, to which it is not added yet
/// </summary>
/// <remarks>
/// The volume, its edition and its series are kept as they were when the volume was added, so that the item can still be recognized
/// after they were deleted.
/// </remarks>
public sealed class OrderDraftItem
{
    #region Properties

    /// <summary>
    /// Volume when it was added
    /// </summary>
    public required VolumeDto Volume { get; init; }

    /// <summary>
    /// Edition of the volume when it was added
    /// </summary>
    public required EditionDto Edition { get; init; }

    /// <summary>
    /// Series of the volume when it was added
    /// </summary>
    public required SeriesDto Series { get; init; }

    /// <summary>
    /// Entered values
    /// </summary>
    public required OrderItemInput Input { get; init; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether the volume can still be ordered
    /// </summary>
    /// <param name="store">Store holding the current volume</param>
    /// <returns><see langword="true"/> if the volume was neither received nor deleted in the meantime</returns>
    public bool IsAvailable(CollectionStore store)
    {
        return store.FindVolume(Volume.Id) is { } volume
               && OrderItemRules.CanBeOrdered(volume.Status);
    }

    #endregion // Methods
}