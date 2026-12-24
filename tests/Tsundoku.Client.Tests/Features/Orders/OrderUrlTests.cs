using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the check of the address of an order
/// </summary>
public sealed class OrderUrlTests
{
    #region Methods

    /// <summary>
    /// Only absolute addresses with an allowed scheme are valid
    /// </summary>
    /// <param name="url">Address</param>
    /// <param name="isValid">Whether the address is valid</param>
    [Theory]
    [InlineData("http://example.com", true)]
    [InlineData("https://example.com/orders?id=1#item", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ftp://example.com/orders/1", false)]
    [InlineData("example.com/orders/1", false)]
    [InlineData("", false)]
    [InlineData("https://example.com/a\0b", false)]
    public void AddressIsChecked(string url, bool isValid)
    {
        Assert.Equal(isValid, OrderUrl.IsValid(url));
    }

    /// <summary>
    /// An address must not be longer than the limit
    /// </summary>
    [Fact]
    public void LengthIsLimited()
    {
        var longest = "https://example.com/".PadRight(OrderLimits.UrlLength, 'a');

        Assert.True(OrderUrl.IsValid(longest));
        Assert.False(OrderUrl.IsValid(longest + "a"));
    }

    #endregion // Methods
}