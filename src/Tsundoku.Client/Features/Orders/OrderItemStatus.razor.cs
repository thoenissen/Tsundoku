using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Icon and text of the state of an order item
/// </summary>
public partial class OrderItemStatus
{
    #region Properties

    /// <summary>
    /// Item
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required OrderItemDto Item { get; set; }

    /// <summary>
    /// Ordered volume, or <see langword="null"/> if it does not exist
    /// </summary>
    [Parameter]
    public VolumeDto? Volume { get; set; }

    /// <summary>
    /// Decides whether the volume is pre-ordered
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Icon and text of the state
    /// </summary>
    /// <remarks>
    /// The volume only matters while the item is open, because another order can contain the same volume.
    /// </remarks>
    private (IconName Icon, string Text) State
    {
        get
        {
            if (Item.IsCancelled)
            {
                return (IconName.Cancelled, L["OrderItemState.Cancelled"]);
            }

            if (Item.DeliveredAt != null)
            {
                return (IconName.Received, L["OrderItemState.Delivered"]);
            }

            return Volume != null && Calendar.IsPreOrdered(Volume)
                       ? (IconName.PreOrdered, L["VolumeStatus.PreOrdered"])
                       : (IconName.Orders, L["VolumeStatus.Ordered"]);
        }
    }

    #endregion // Properties
}