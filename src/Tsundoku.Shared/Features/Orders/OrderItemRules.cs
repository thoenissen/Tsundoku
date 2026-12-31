using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Rules that connect order items with the status of their volumes
/// </summary>
/// <remarks>
/// The client applies commands before the server confirms them, so both sides use the same rules.
/// </remarks>
public static class OrderItemRules
{
    #region Methods

    /// <summary>
    /// Checks whether a volume can be added to an order
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <returns><see langword="true"/> if the volume is not received; a volume that is already ordered can be ordered again</returns>
    public static bool CanBeOrdered(VolumeStatus status)
    {
        return status != VolumeStatus.Received;
    }

    /// <summary>
    /// Checks whether the delivery of an order item is outstanding
    /// </summary>
    /// <param name="isCancelled">Whether the item is cancelled</param>
    /// <param name="deliveredAt">Point in time of the delivery</param>
    /// <returns><see langword="true"/> if the item is neither cancelled nor delivered</returns>
    public static bool IsOpen(bool isCancelled, DateTimeOffset? deliveredAt)
    {
        return isCancelled == false
               && deliveredAt == null;
    }

    /// <summary>
    /// Gets the status of a volume after one of its open order items was cancelled, or deleted together with its order
    /// </summary>
    /// <param name="status">Status before the cancellation or deletion</param>
    /// <param name="hasOtherOpenItem">Whether another order item of the volume is open, without the ones of a deleted order</param>
    /// <returns><see cref="VolumeStatus.Wishlist"/> if the volume is ordered and no other item is open; otherwise <paramref name="status"/></returns>
    public static VolumeStatus GetStatusAfterCancellation(VolumeStatus status, bool hasOtherOpenItem)
    {
        return status == VolumeStatus.Ordered && hasOtherOpenItem == false
                   ? VolumeStatus.Wishlist
                   : status;
    }

    #endregion // Methods
}