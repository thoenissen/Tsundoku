using System.Globalization;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the list of orders
/// </summary>
public sealed class OrderListPageTests : ClientTestContext
{
    #region Properties

    /// <summary>
    /// Store the page reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// An order links to its page and shows its shop, its date, the total and the progress of the delivery
    /// </summary>
    [Fact]
    public void OrderShowsValues()
    {
        var order = SyncTestData.CreateOrder();

        Store.ApplyChanges(SyncTestData.CreateChanges(1, order, CreateItem(order, 7.5m), CreateDeliveredItem(order, 5)), []);

        var cut = Render<OrderListPage>();
        var item = cut.Find(".order-list a");

        Assert.Equal($"orders/{order.Id}", item.GetAttribute("href"));
        Assert.Equal("Shop", item.QuerySelector(".media-summary__title")?.TextContent);
        Assert.Equal([
                         CultureFormatting.FormatDate(order.OrderDate, CultureInfo.CurrentCulture),
                         $"Total: {FormatPrice(12.5m)}",
                         "1 of 2 delivered"
                     ],
                     GetDetails(cut));
    }

    /// <summary>
    /// Missing prices are marked, and cancelled items are counted separately
    /// </summary>
    [Fact]
    public void MissingPricesAndCancelledItemsAreShown()
    {
        var order = SyncTestData.CreateOrder();
        var cancelled = CreateItem(order, 100) with
                                               {
                                                   IsCancelled = true
                                               };

        Store.ApplyChanges(SyncTestData.CreateChanges(1, order, CreateItem(order, 7.5m), CreateItem(order, null), cancelled), []);

        var cut = Render<OrderListPage>();

        Assert.Equal([$"Total: {FormatPrice(7.5m)} (prices missing)", "0 of 2 delivered", "1 cancelled"], GetDetails(cut).Skip(1));
    }

    /// <summary>
    /// The list starts with the open orders and can show the completed ones or all, starting with the newest
    /// </summary>
    [Fact]
    public void FilterSeparatesOpenAndCompletedOrders()
    {
        LoadOrders();

        var cut = Render<OrderListPage>();

        Assert.Equal(nameof(OrderState.Open), cut.Find("#orders-state").GetAttribute("value"));
        Assert.Equal(["All orders", "Open", "Completed"], cut.FindAll("#orders-state option").Select(option => option.TextContent));
        Assert.Equal(["Open"], GetShops(cut));

        cut.Find("#orders-state").Change(nameof(OrderState.Completed));

        Assert.Equal(["Cancelled", "Delivered"], GetShops(cut));

        cut.Find("#orders-state").Change(string.Empty);

        Assert.Equal(["Cancelled", "Open", "Delivered"], GetShops(cut));
    }

    /// <summary>
    /// The filter is still applied and visible after the user has left the page and returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FilterIsKeptWhenPageIsReopened()
    {
        LoadOrders();

        Render<OrderListPage>().Find("#orders-state").Change(nameof(OrderState.Completed));

        await DisposeComponentsAsync();

        var reopened = Render<OrderListPage>();

        Assert.Equal(nameof(OrderState.Completed), reopened.Find("#orders-state").GetAttribute("value"));
        Assert.Equal(["Cancelled", "Delivered"], GetShops(reopened));
    }

    /// <summary>
    /// The page reports that there are no orders instead of offering a filter
    /// </summary>
    [Fact]
    public void MissingOrdersAreReported()
    {
        Store.ApplyChanges(SyncTestData.CreateChanges(0), []);

        var cut = Render<OrderListPage>();

        Assert.Contains("There are no orders yet.", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("#orders-state"));
    }

    /// <summary>
    /// The page reports that no order matches and keeps the filter
    /// </summary>
    [Fact]
    public void NoMatchesAreReported()
    {
        Store.ApplyChanges(SyncTestData.CreateChanges(1, SyncTestData.CreateOrder()), []);

        var cut = Render<OrderListPage>();

        Assert.Equal("No order matches the filter.", cut.Find("[role='status']").TextContent);
        Assert.Empty(cut.FindAll(".order-list"));
        Assert.Single(cut.FindAll("#orders-state"));
    }

    /// <summary>
    /// The page shows that the collection is loading and then the orders as soon as they have arrived
    /// </summary>
    [Fact]
    public void LoadingIsShownUntilCollectionIsLoaded()
    {
        var cut = Render<OrderListPage>();

        Assert.Single(cut.FindAll(".loading-indicator"));

        LoadOrders();

        cut.WaitForAssertion(() => Assert.Equal(["Open"], GetShops(cut)));
        Assert.Empty(cut.FindAll(".loading-indicator"));
    }

    /// <summary>
    /// A failed load is reported with a button that reloads the application
    /// </summary>
    [Fact]
    public void LoadFailureOffersReload()
    {
        var cut = Render<OrderListPage>();

        Store.ReportLoadFailure();

        cut.WaitForAssertion(() => Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal));

        cut.Find("button").Click();

        Assert.True(Navigation.History.First().Options.ForceLoad);
    }

    /// <summary>
    /// A cancelled item completes the order at once, before the server has confirmed it
    /// </summary>
    [Fact]
    public void ListFollowsPendingCommands()
    {
        var order = SyncTestData.CreateOrder();
        var item = CreateItem(order, 7.5m);

        Store.ApplyChanges(SyncTestData.CreateChanges(1, order, item), []);

        var cut = Render<OrderListPage>();

        Assert.Equal(["Shop"], GetShops(cut));

        Store.AddPending([OrderCommands.CancelItem(item)], DateTimeOffset.UnixEpoch);

        cut.WaitForAssertion(() => Assert.Equal("No order matches the filter.", cut.Find("[role='status']").TextContent));
    }

    /// <summary>
    /// The button that creates an order is offered while the collection is loading, without orders and with orders
    /// </summary>
    [Fact]
    public void OrderCanBeCreated()
    {
        var cut = Render<OrderListPage>();

        AssertCreateLink(cut);

        Store.ApplyChanges(SyncTestData.CreateChanges(0), []);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".loading-indicator")));
        AssertCreateLink(cut);

        LoadOrders();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".order-list")));
        AssertCreateLink(cut);
    }

    /// <summary>
    /// Asserts that the button that creates an order is shown
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertCreateLink(IRenderedComponent<OrderListPage> cut)
    {
        Assert.Equal("New order", cut.Find("a[href='orders/new']").TextContent);
    }

    /// <summary>
    /// Formats a price the way the page shows it
    /// </summary>
    /// <param name="price">Price</param>
    /// <returns>The formatted price</returns>
    private static string FormatPrice(decimal price)
    {
        return CultureFormatting.FormatCurrency(price, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Gets the shops of the listed orders
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The shops in the order of the list</returns>
    private static IEnumerable<string> GetShops(IRenderedComponent<OrderListPage> cut)
    {
        return cut.FindAll(".order-list .media-summary__title")
                  .Select(title => title.TextContent);
    }

    /// <summary>
    /// Gets the values shown below the shops
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The values</returns>
    private static IEnumerable<string> GetDetails(IRenderedComponent<OrderListPage> cut)
    {
        return cut.FindAll(".order-list .media-summary__detail")
                  .Select(detail => detail.TextContent);
    }

    /// <summary>
    /// Creates an open item
    /// </summary>
    /// <param name="order">Order containing the item</param>
    /// <param name="price">Price</param>
    /// <returns>The item</returns>
    private static OrderItemDto CreateItem(OrderDto order, decimal? price)
    {
        return SyncTestData.CreateOrderItem(order.Id, Guid.CreateVersion7()) with
                                                                             {
                                                                                 Price = price
                                                                             };
    }

    /// <summary>
    /// Creates a delivered item
    /// </summary>
    /// <param name="order">Order containing the item</param>
    /// <param name="price">Price</param>
    /// <returns>The item</returns>
    private static OrderItemDto CreateDeliveredItem(OrderDto order, decimal? price)
    {
        return CreateItem(order, price) with
                                        {
                                            DeliveredAt = DateTimeOffset.UnixEpoch
                                        };
    }

    /// <summary>
    /// Loads three orders named after the state of their items; the cancelled one is the newest and the delivered one the oldest
    /// </summary>
    private void LoadOrders()
    {
        var delivered = SyncTestData.CreateOrder() with
                                                   {
                                                       Shop = "Delivered",
                                                       OrderDate = new DateOnly(2026, 12, 1)
                                                   };
        var open = SyncTestData.CreateOrder() with
                                              {
                                                  Shop = "Open",
                                                  OrderDate = new DateOnly(2026, 12, 2)
                                              };
        var cancelled = SyncTestData.CreateOrder() with
                                                   {
                                                       Shop = "Cancelled",
                                                       OrderDate = new DateOnly(2026, 12, 3)
                                                   };

        Store.ApplyChanges(SyncTestData.CreateChanges(1,
                                                      delivered,
                                                      open,
                                                      cancelled,
                                                      CreateDeliveredItem(delivered, 5),
                                                      CreateItem(open, 5),
                                                      CreateDeliveredItem(open, 5),
                                                      CreateItem(cancelled, 5) with
                                                                               {
                                                                                   IsCancelled = true
                                                                               }),
                           []);
    }

    #endregion // Methods
}