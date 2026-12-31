using Microsoft.Extensions.Localization;

using Tsundoku.Client.Components;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Formats the values derived from the items of an order
/// </summary>
public static class OrderText
{
    #region Methods

    /// <summary>
    /// Formats the total price of an order
    /// </summary>
    /// <param name="entry">Order with the values derived from its items</param>
    /// <param name="localizer">Localizer providing the mark for missing prices</param>
    /// <returns>The formatted price, which is marked if the price of an item is missing</returns>
    public static string FormatTotal(OrderOverviewEntry entry, IStringLocalizer<SharedResources> localizer)
    {
        var price = ValueText.FormatPrice(entry.TotalPrice);

        return entry.HasMissingPrice
                   ? localizer["Orders.IncompleteTotal", price]
                   : price;
    }

    #endregion // Methods
}