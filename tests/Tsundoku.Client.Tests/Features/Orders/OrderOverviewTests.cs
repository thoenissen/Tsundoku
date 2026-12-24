using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the values derived from the items of an order
/// </summary>
public sealed class OrderOverviewTests
{
    #region Fields

    /// <summary>
    /// Order containing the items
    /// </summary>
    private readonly OrderDto _order = SyncTestData.CreateOrder();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// An order is completed when all items are delivered or cancelled, also if it has no items
    /// </summary>
    /// <param name="delivered">Number of delivered items</param>
    /// <param name="cancelled">Number of cancelled items</param>
    /// <param name="open">Number of open items</param>
    /// <param name="expected">Whether the order is expected to be completed</param>
    [Theory]
    [InlineData(2, 0, 0, true)]
    [InlineData(0, 2, 0, true)]
    [InlineData(1, 1, 0, true)]
    [InlineData(0, 0, 0, true)]
    [InlineData(1, 1, 1, false)]
    [InlineData(0, 0, 1, false)]
    public void OrderIsCompletedWithoutOpenItems(int delivered, int cancelled, int open, bool expected)
    {
        var entry = OrderOverview.CreateEntry(_order,
                                              [
                                                  .. Enumerable.Range(0, delivered).Select(_ => CreateDeliveredItem()),
                                                  .. Enumerable.Range(0, cancelled).Select(_ => CreateCancelledItem()),
                                                  .. Enumerable.Range(0, open).Select(_ => CreateItem())
                                              ]);

        Assert.Equal(expected, entry.IsCompleted);
        Assert.Equal((delivered + open, delivered, cancelled), (entry.ItemCount, entry.DeliveredCount, entry.CancelledCount));
        Assert.Same(_order, entry.Order);
    }

    /// <summary>
    /// The total contains the known prices of the items that are not cancelled
    /// </summary>
    [Fact]
    public void TotalContainsPricesOfItemsNotCancelled()
    {
        var entry = OrderOverview.CreateEntry(_order, [CreateItem(7.5m), CreateDeliveredItem(12.99m), CreateCancelledItem(100), CreateCancelledItem()]);

        Assert.Equal((20.49m, false), (entry.TotalPrice, entry.HasMissingPrice));
    }

    /// <summary>
    /// A missing price is reported, and there is no total if no price is known
    /// </summary>
    [Fact]
    public void MissingPricesAreReported()
    {
        var partly = OrderOverview.CreateEntry(_order, [CreateItem(7.5m), CreateItem()]);
        var unknown = OrderOverview.CreateEntry(_order, [CreateItem(), CreateCancelledItem(7.5m)]);

        Assert.Equal((7.5m, true), (partly.TotalPrice, partly.HasMissingPrice));
        Assert.Equal((null, true), (unknown.TotalPrice, unknown.HasMissingPrice));
    }

    /// <summary>
    /// The total is 0 if nothing has to be paid
    /// </summary>
    [Fact]
    public void TotalIsZeroWithoutActiveItems()
    {
        var empty = OrderOverview.CreateEntry(_order, []);
        var cancelled = OrderOverview.CreateEntry(_order, [CreateCancelledItem(7.5m)]);

        Assert.Equal((0m, false), (empty.TotalPrice, empty.HasMissingPrice));
        Assert.Equal((0m, false), (cancelled.TotalPrice, cancelled.HasMissingPrice));
    }

    /// <summary>
    /// The newest order comes first, the last created one first on the same date, and every order only gets its own items
    /// </summary>
    [Fact]
    public void NewestOrderComesFirst()
    {
        var store = new CollectionStore();
        var orders = new[] { (Day: 1, Created: 3), (Day: 2, Created: 1), (Day: 2, Created: 2) }.Select(entry => SyncTestData.CreateOrder() with
                                                                                                                                           {
                                                                                                                                               Id = Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(entry.Created)),
                                                                                                                                               OrderDate = new DateOnly(2026, 12, entry.Day)
                                                                                                                                           })
                                                                                               .ToList();

        store.ApplyChanges(SyncTestData.CreateChanges(1, [.. orders, SyncTestData.CreateOrderItem(orders[1].Id, Guid.CreateVersion7())]), []);

        var entries = OrderOverview.Create(store);

        Assert.Equal([orders[2], orders[1], orders[0]], entries.Select(entry => entry.Order));
        Assert.Equal([0, 1, 0], entries.Select(entry => entry.ItemCount));
    }

    /// <summary>
    /// Creates an open item
    /// </summary>
    /// <param name="price">Price</param>
    /// <returns>The item</returns>
    private OrderItemDto CreateItem(decimal? price = null)
    {
        return SyncTestData.CreateOrderItem(_order.Id, Guid.CreateVersion7()) with
                                                                              {
                                                                                  Price = price
                                                                              };
    }

    /// <summary>
    /// Creates a delivered item
    /// </summary>
    /// <param name="price">Price</param>
    /// <returns>The item</returns>
    private OrderItemDto CreateDeliveredItem(decimal? price = null)
    {
        return CreateItem(price) with
                                 {
                                     DeliveredAt = DateTimeOffset.UnixEpoch
                                 };
    }

    /// <summary>
    /// Creates a cancelled item
    /// </summary>
    /// <param name="price">Price</param>
    /// <returns>The item</returns>
    private OrderItemDto CreateCancelledItem(decimal? price = null)
    {
        return CreateItem(price) with
                                 {
                                     IsCancelled = true
                                 };
    }

    #endregion // Methods
}