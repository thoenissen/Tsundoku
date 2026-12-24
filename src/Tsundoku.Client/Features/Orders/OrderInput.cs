using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Values entered to describe an order
/// </summary>
public sealed class OrderInput
{
    #region Properties

    /// <summary>
    /// Entered name of the shop
    /// </summary>
    public string? Shop { get; set; }

    /// <summary>
    /// Date of the order, or <see langword="null"/> if it was left blank
    /// </summary>
    public DateOnly? OrderDate { get; set; }

    /// <summary>
    /// Entered address of the order in the shop, or blank if it is unknown
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    /// Entered order number, or blank if it is unknown
    /// </summary>
    public string? OrderNumber { get; set; }

    /// <summary>
    /// Whether <see cref="Shop"/> is present and not too long
    /// </summary>
    public bool IsShopValid => ParseShop() is { Length: <= OrderLimits.ShopLength };

    /// <summary>
    /// Whether <see cref="OrderDate"/> is present
    /// </summary>
    public bool IsOrderDateValid => OrderDate != null;

    /// <summary>
    /// Whether <see cref="Url"/> is blank or an allowed address
    /// </summary>
    public bool IsUrlValid => ParseUrl() is not { } url || OrderUrl.IsValid(url);

    /// <summary>
    /// Whether <see cref="OrderNumber"/> is not too long
    /// </summary>
    public bool IsOrderNumberValid => (ParseOrderNumber()?.Length ?? 0) <= OrderLimits.OrderNumberLength;

    /// <summary>
    /// Whether all values are valid
    /// </summary>
    public bool IsValid => IsShopValid && IsOrderDateValid && IsUrlValid && IsOrderNumberValid;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the input for editing an order
    /// </summary>
    /// <param name="order">Order</param>
    /// <returns>The input with the values of the order</returns>
    public static OrderInput FromOrder(OrderDto order)
    {
        return new OrderInput
               {
                   Shop = order.Shop,
                   OrderDate = order.OrderDate,
                   Url = order.Url,
                   OrderNumber = order.OrderNumber
               };
    }

    /// <summary>
    /// Gets the name of the shop to store
    /// </summary>
    /// <returns>The name without surrounding whitespace, or <see langword="null"/> if it was left blank</returns>
    public string? ParseShop()
    {
        return Trim(Shop);
    }

    /// <summary>
    /// Gets the address to store
    /// </summary>
    /// <returns>The address without surrounding whitespace, or <see langword="null"/> if it was left blank</returns>
    public string? ParseUrl()
    {
        return Trim(Url);
    }

    /// <summary>
    /// Gets the order number to store
    /// </summary>
    /// <returns>The order number without surrounding whitespace, or <see langword="null"/> if it was left blank</returns>
    public string? ParseOrderNumber()
    {
        return Trim(OrderNumber);
    }

    /// <summary>
    /// Removes surrounding whitespace
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>The text, or <see langword="null"/> if it is blank</returns>
    private static string? Trim(string? text)
    {
        return string.IsNullOrWhiteSpace(text)
                   ? null
                   : text.Trim();
    }

    #endregion // Methods
}