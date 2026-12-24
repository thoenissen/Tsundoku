namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Replaces all editable values of an order item, which can also be cancelled or delivered
/// </summary>
public sealed record UpdateOrderItemCommand : OrderItemDataCommand;