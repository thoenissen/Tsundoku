namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Replaces all editable values of an order; its items stay unchanged
/// </summary>
public sealed record UpdateOrderCommand : OrderDataCommand;