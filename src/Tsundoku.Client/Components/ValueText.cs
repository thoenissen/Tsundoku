using System.Globalization;

using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Components;

/// <summary>
/// Formats values in the current culture and marks the missing ones
/// </summary>
public static class ValueText
{
    #region Constants

    /// <summary>
    /// Text shown instead of a missing value
    /// </summary>
    public const string MissingValue = "–";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Gets a text to show
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>The text, or a placeholder if it is blank</returns>
    public static string GetTextOrPlaceholder(string? text)
    {
        return string.IsNullOrWhiteSpace(text)
                   ? MissingValue
                   : text;
    }

    /// <summary>
    /// Formats a date
    /// </summary>
    /// <param name="date">Date</param>
    /// <returns>The formatted date, or a placeholder if it is missing</returns>
    public static string FormatDate(DateOnly? date)
    {
        return date == null
                   ? MissingValue
                   : CultureFormatting.FormatDate(date.Value, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Formats a price
    /// </summary>
    /// <param name="price">Price</param>
    /// <returns>The formatted price, or a placeholder if it is missing</returns>
    public static string FormatPrice(decimal? price)
    {
        return price == null
                   ? MissingValue
                   : CultureFormatting.FormatCurrency(price.Value, CultureInfo.CurrentCulture);
    }

    #endregion // Methods
}