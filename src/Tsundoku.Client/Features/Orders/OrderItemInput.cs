using System.Globalization;

using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Values entered to create or edit an order item
/// </summary>
/// <remarks>
/// The price is kept as entered, so that a text that is no price is reported instead of replaced by the previous price.
/// </remarks>
public sealed class OrderItemInput
{
    #region Properties

    /// <summary>
    /// Entered price, or blank if it is unknown
    /// </summary>
    public string? Price { get; set; }

    /// <summary>
    /// Expected delivery date, or <see langword="null"/> if it is unknown
    /// </summary>
    public DateOnly? ExpectedDeliveryDate { get; set; }

    /// <summary>
    /// Whether <see cref="Price"/> is blank or an allowed amount
    /// </summary>
    public bool IsPriceValid => string.IsNullOrWhiteSpace(Price) || ParsePrice() != null;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the input for editing an order item
    /// </summary>
    /// <param name="item">Item</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    /// <returns>The input with the values of the item</returns>
    public static OrderItemInput FromItem(OrderItemDto item, CultureInfo culture)
    {
        return new OrderItemInput
               {
                   Price = FormatPrice(item.Price, culture),
                   ExpectedDeliveryDate = item.ExpectedDeliveryDate
               };
    }

    /// <summary>
    /// Creates the input for ordering a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="today">Current date</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    /// <returns>The input with the list price, and with the release date as expected delivery date if it is after today</returns>
    /// <remarks>
    /// A volume that is already released would otherwise count as an overdue delivery from the moment it is ordered.
    /// </remarks>
    public static OrderItemInput FromVolume(VolumeDto volume, DateOnly today, CultureInfo culture)
    {
        return new OrderItemInput
               {
                   Price = FormatPrice(volume.ListPrice, culture),
                   ExpectedDeliveryDate = volume.ReleaseDate > today
                                              ? volume.ReleaseDate
                                              : null
               };
    }

    /// <summary>
    /// Converts <see cref="Price"/>
    /// </summary>
    /// <returns>The amount, or <see langword="null"/> if the text is blank or no allowed amount</returns>
    public decimal? ParsePrice()
    {
        return VolumeText.ParsePrice(Price);
    }

    /// <summary>
    /// Formats a price for its input
    /// </summary>
    /// <param name="price">Price, or <see langword="null"/> if it is unknown</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    /// <returns>The text, or <see langword="null"/> if the price is unknown</returns>
    private static string? FormatPrice(decimal? price, CultureInfo culture)
    {
        return price?.ToString("0.00", culture);
    }

    #endregion // Methods
}