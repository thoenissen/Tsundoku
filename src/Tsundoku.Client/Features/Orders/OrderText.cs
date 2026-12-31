using System.Globalization;

using Microsoft.Extensions.Localization;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Formats the title of an order item and the values derived from the items of an order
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

    /// <summary>
    /// Formats the title of an order item
    /// </summary>
    /// <param name="series">Series of the volume, or <see langword="null"/> if it does not exist</param>
    /// <param name="volume">Ordered volume</param>
    /// <param name="localizer">Localizer providing the title of a volume without label</param>
    /// <returns>The title of the series and the volume</returns>
    public static string FormatItemTitle(SeriesDto? series, VolumeDto volume, IStringLocalizer<SharedResources> localizer)
    {
        var volumeTitle = string.IsNullOrWhiteSpace(volume.Label)
                              ? localizer["VolumeDetail.Title", VolumeText.FormatNumber(volume.Number, CultureInfo.CurrentCulture)].Value
                              : volume.Label;

        return series == null
                   ? volumeTitle
                   : $"{series.TitleRomaji} – {volumeTitle}";
    }

    #endregion // Methods
}