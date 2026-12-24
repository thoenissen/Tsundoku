using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Aggregates the items of orders
/// </summary>
public static class OrderOverview
{
    #region Methods

    /// <summary>
    /// Creates the entries of all orders
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <returns>The entries, starting with the newest order</returns>
    /// <remarks>
    /// Every list query of the store reads all entities of its type, so the order items are read once and grouped here.
    /// </remarks>
    public static IReadOnlyList<OrderOverviewEntry> Create(CollectionStore store)
    {
        var items = store.GetOrderItems().ToLookup(item => item.OrderId);

        return store.GetOrders()
                    .OrderByDescending(order => order.OrderDate)
                    .ThenByDescending(order => order.Id)
                    .Select(order => CreateEntry(order, items[order.Id].ToList()))
                    .ToList();
    }

    /// <summary>
    /// Creates the entry of an order
    /// </summary>
    /// <param name="order">Order</param>
    /// <param name="items">Items of the order</param>
    /// <returns>The entry</returns>
    public static OrderOverviewEntry CreateEntry(OrderDto order, IReadOnlyList<OrderItemDto> items)
    {
        var activeItems = items.Where(item => item.IsCancelled == false).ToList();
        var prices = activeItems.Where(item => item.Price != null).ToList();

        return new OrderOverviewEntry
               {
                   Order = order,
                   ItemCount = activeItems.Count,
                   DeliveredCount = activeItems.Count(item => item.DeliveredAt != null),
                   CancelledCount = items.Count - activeItems.Count,
                   TotalPrice = activeItems.Count > 0 && prices.Count == 0
                                    ? null
                                    : prices.Sum(item => item.Price),
                   HasMissingPrice = prices.Count < activeItems.Count,
                   IsCompleted = items.Any(item => OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt)) == false
               };
    }

    #endregion // Methods
}