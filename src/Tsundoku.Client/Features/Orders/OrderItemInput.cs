using System.Globalization;

using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Values entered to edit an order item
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
                   Price = item.Price?.ToString("0.00", culture),
                   ExpectedDeliveryDate = item.ExpectedDeliveryDate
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

    #endregion // Methods
}