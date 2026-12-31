using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Deletes an order with its items in every state, which puts the volumes of the open ones back on the wishlist according to
/// <see cref="OrderItemRules.GetStatusAfterCancellation"/>
/// </summary>
public sealed record DeleteOrderCommand : SyncCommand;