using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Cancels an order item, which puts its volume back on the wishlist according to <see cref="OrderItemRules.GetStatusAfterCancellation"/>
/// </summary>
public sealed record CancelOrderItemCommand : SyncCommand;