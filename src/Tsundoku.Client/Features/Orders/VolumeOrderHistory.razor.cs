using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Orders a volume was part of
/// </summary>
public partial class VolumeOrderHistory
{
    #region Properties

    /// <summary>
    /// Volume
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required VolumeDto Volume { get; set; }

    /// <summary>
    /// Items of the volume with their orders, in the order in which they are shown
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<(OrderItemDto Item, OrderDto Order)> Orders { get; set; }

    #endregion // Properties
}