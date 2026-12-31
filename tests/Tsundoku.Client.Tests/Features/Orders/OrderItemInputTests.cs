using System.Globalization;

using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the values entered to create or edit an order item
/// </summary>
public sealed class OrderItemInputTests
{
    #region Methods

    /// <summary>
    /// The price is shown with the decimal separator of the culture and read back unchanged
    /// </summary>
    /// <param name="culture">Culture</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData("en", "7.50")]
    [InlineData("de", "7,50")]
    public void PriceFollowsCulture(string culture, string expected)
    {
        var item = SyncTestData.CreateOrderItem(Guid.CreateVersion7(), Guid.CreateVersion7()) with
                                                                                              {
                                                                                                  Price = 7.5m,
                                                                                                  ExpectedDeliveryDate = new DateOnly(2026, 12, 15)
                                                                                              };
        var input = OrderItemInput.FromItem(item, CultureInfo.GetCultureInfo(culture));

        Assert.Equal((expected, item.ExpectedDeliveryDate), (input.Price, input.ExpectedDeliveryDate));
        Assert.Equal((true, 7.5m), (input.IsPriceValid, input.ParsePrice()));
    }

    /// <summary>
    /// The price is optional and must be storable as entered
    /// </summary>
    /// <param name="text">Entered text</param>
    /// <param name="isValid">Whether the text is valid</param>
    [Theory]
    [InlineData(null, true)]
    [InlineData(" ", true)]
    [InlineData("0", true)]
    [InlineData(" 7,50 ", true)]
    [InlineData("99999999.99", true)]
    [InlineData("100000000", false)]
    [InlineData("1.000", false)]
    [InlineData("-1", false)]
    [InlineData("cheap", false)]
    public void PriceIsChecked(string? text, bool isValid)
    {
        var input = new OrderItemInput
                    {
                        Price = text
                    };

        Assert.Equal(isValid, input.IsPriceValid);
    }

    /// <summary>
    /// A blank price is missing
    /// </summary>
    [Fact]
    public void BlankPriceIsMissing()
    {
        var input = OrderItemInput.FromItem(SyncTestData.CreateOrderItem(Guid.CreateVersion7(), Guid.CreateVersion7()), CultureInfo.InvariantCulture);

        Assert.Null(input.Price);
        Assert.Null(input.ParsePrice());
        Assert.Null(input.ExpectedDeliveryDate);
    }

    /// <summary>
    /// An ordered volume has its list price, shown with the decimal separator of the culture
    /// </summary>
    /// <param name="culture">Culture, or a blank text for the invariant one</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData("", "7.50")]
    [InlineData("de", "7,50")]
    public void VolumeDefaultsToListPrice(string culture, string expected)
    {
        var volume = CreateVolume() with
                                    {
                                        ListPrice = 7.5m
                                    };

        Assert.Equal(expected, OrderItemInput.FromVolume(volume, new DateOnly(2026, 12, 10), CultureInfo.GetCultureInfo(culture)).Price);
    }

    /// <summary>
    /// A volume without list price and release date has blank values
    /// </summary>
    [Fact]
    public void VolumeWithoutValuesHasBlankDefaults()
    {
        var input = OrderItemInput.FromVolume(CreateVolume(), new DateOnly(2026, 12, 10), CultureInfo.InvariantCulture);

        Assert.Null(input.Price);
        Assert.Null(input.ExpectedDeliveryDate);
    }

    /// <summary>
    /// The release date is the expected delivery date only if it is after today
    /// </summary>
    /// <param name="day">Day in December on which the volume is released; today is December 10</param>
    /// <param name="isExpected">Whether the release date is taken over</param>
    [Theory]
    [InlineData(9, false)]
    [InlineData(10, false)]
    [InlineData(11, true)]
    public void VolumeDefaultsToReleaseDateInFuture(int day, bool isExpected)
    {
        var volume = CreateVolume() with
                                    {
                                        ReleaseDate = new DateOnly(2026, 12, day)
                                    };
        var input = OrderItemInput.FromVolume(volume, new DateOnly(2026, 12, 10), CultureInfo.InvariantCulture);

        Assert.Equal(isExpected ? volume.ReleaseDate : null, input.ExpectedDeliveryDate);
    }

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <returns>The volume</returns>
    private static VolumeDto CreateVolume()
    {
        return SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries()));
    }

    #endregion // Methods
}