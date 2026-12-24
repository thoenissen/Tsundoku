using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Creates an order with its items and sets the ordered volumes to <see cref="VolumeStatus.Ordered"/>
/// </summary>
/// <remarks>
/// The items are part of the command, because every command is a transaction of its own: separate commands could leave an order with only
/// some of its volumes. If one of the volumes cannot be ordered, nothing is created.
/// </remarks>
public sealed record CreateOrderCommand : OrderDataCommand
{
    #region Properties

    /// <summary>
    /// Items of the order, at least one
    /// </summary>
    public required IReadOnlyList<CreateOrderItem> Items { get; init; }

    #endregion // Properties
}