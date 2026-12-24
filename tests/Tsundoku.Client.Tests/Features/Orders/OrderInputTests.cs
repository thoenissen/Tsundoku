using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the values entered to describe an order
/// </summary>
public sealed class OrderInputTests
{
    #region Methods

    /// <summary>
    /// The values of an order are taken over unchanged
    /// </summary>
    [Fact]
    public void InputContainsValuesOfOrder()
    {
        var order = SyncTestData.CreateOrder() with
                                               {
                                                   Url = "https://example.com/orders/1",
                                                   OrderNumber = "A-1"
                                               };
        var input = OrderInput.FromOrder(order);

        Assert.True(input.IsValid);
        Assert.Equal((order.Shop, order.OrderDate, order.Url, order.OrderNumber), (input.ParseShop(), input.OrderDate, input.ParseUrl(), input.ParseOrderNumber()));
    }

    /// <summary>
    /// Surrounding whitespace is removed
    /// </summary>
    [Fact]
    public void TextIsTrimmed()
    {
        var input = CreateInput();

        input.Shop = " Shop ";
        input.Url = " https://example.com ";
        input.OrderNumber = " A-1 ";

        Assert.True(input.IsValid);
        Assert.Equal(("Shop", "https://example.com", "A-1"), (input.ParseShop(), input.ParseUrl(), input.ParseOrderNumber()));
    }

    /// <summary>
    /// The address and the order number are optional, the shop and the date are not
    /// </summary>
    /// <param name="blank">Blank text</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void BlankTextIsMissing(string? blank)
    {
        var input = CreateInput();

        input.Url = blank;
        input.OrderNumber = blank;

        Assert.True(input.IsValid);
        Assert.Null(input.ParseUrl());
        Assert.Null(input.ParseOrderNumber());

        input.Shop = blank;

        Assert.Equal((false, false), (input.IsShopValid, input.IsValid));

        input = CreateInput();
        input.OrderDate = null;

        Assert.Equal((false, false), (input.IsOrderDateValid, input.IsValid));
    }

    /// <summary>
    /// The length without surrounding whitespace is limited
    /// </summary>
    [Fact]
    public void LengthIsLimited()
    {
        var input = CreateInput();

        input.Shop = $" {new string('a', OrderLimits.ShopLength)} ";
        input.OrderNumber = $" {new string('1', OrderLimits.OrderNumberLength)} ";

        Assert.True(input.IsValid);

        input.Shop = new string('a', OrderLimits.ShopLength + 1);
        input.OrderNumber = new string('1', OrderLimits.OrderNumberLength + 1);

        Assert.Equal((false, false, false), (input.IsShopValid, input.IsOrderNumberValid, input.IsValid));
    }

    /// <summary>
    /// An address that cannot be opened as a link to a shop is invalid
    /// </summary>
    /// <param name="url">Entered address</param>
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("example.com/orders/1")]
    public void InvalidUrlIsReported(string url)
    {
        var input = CreateInput();

        input.Url = url;

        Assert.Equal((false, false), (input.IsUrlValid, input.IsValid));
    }

    /// <summary>
    /// Creates a valid input
    /// </summary>
    /// <returns>The input</returns>
    private static OrderInput CreateInput()
    {
        return OrderInput.FromOrder(SyncTestData.CreateOrder());
    }

    #endregion // Methods
}