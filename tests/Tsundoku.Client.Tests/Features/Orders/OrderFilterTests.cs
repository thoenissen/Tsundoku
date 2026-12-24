using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Tests.Features.Sync;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the filter of the list of orders
/// </summary>
public sealed class OrderFilterTests
{
    #region Methods

    /// <summary>
    /// Only open orders are shown until the user selects something else
    /// </summary>
    [Fact]
    public void OpenOrdersAreSelectedInitially()
    {
        Assert.Equal(OrderState.Open, new OrderFilter().State);
    }

    /// <summary>
    /// The filter compares the state of the order
    /// </summary>
    /// <param name="state">Selected state, or <see langword="null"/> for all orders</param>
    /// <param name="matchesOpen">Whether an open order is expected to match</param>
    /// <param name="matchesCompleted">Whether a completed order is expected to match</param>
    [Theory]
    [InlineData(null, true, true)]
    [InlineData(OrderState.Open, true, false)]
    [InlineData(OrderState.Completed, false, true)]
    public void StateIsCompared(OrderState? state, bool matchesOpen, bool matchesCompleted)
    {
        var filter = new OrderFilter
                     {
                         State = state
                     };
        var order = SyncTestData.CreateOrder();
        var open = OrderOverview.CreateEntry(order, [SyncTestData.CreateOrderItem(order.Id, Guid.CreateVersion7())]);
        var completed = OrderOverview.CreateEntry(order, []);

        Assert.Equal((matchesOpen, matchesCompleted), (filter.Matches(open), filter.Matches(completed)));
    }

    #endregion // Methods
}