using System.Globalization;

namespace Tsundoku.Shared.Localization;

/// <summary>
/// Culture-aware formatting of dates and amounts
/// </summary>
/// <remarks>
/// All amounts are in euros. The culture only decides about the number format and the position of the currency symbol.
/// </remarks>
public static class CultureFormatting
{
    #region Constants

    /// <summary>
    /// Symbol of the euro
    /// </summary>
    public const string EuroSymbol = "€";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Formats an amount in euros
    /// </summary>
    /// <param name="amount">Amount in euros</param>
    /// <param name="culture">Culture deciding about the format</param>
    /// <returns>The formatted amount, for example <c>€7.00</c> or <c>7,00 €</c></returns>
    public static string FormatCurrency(decimal amount, CultureInfo culture)
    {
        var format = (NumberFormatInfo)culture.NumberFormat.Clone();

        format.CurrencySymbol = EuroSymbol;
        format.CurrencyDecimalDigits = 2;

        return amount.ToString("C", format);
    }

    /// <summary>
    /// Formats a date in the short date pattern of a culture
    /// </summary>
    /// <param name="date">Date</param>
    /// <param name="culture">Culture deciding about the format</param>
    /// <returns>The formatted date, for example <c>3/14/2026</c> or <c>14.03.2026</c></returns>
    public static string FormatDate(DateOnly date, CultureInfo culture)
    {
        return date.ToString("d", culture);
    }

    #endregion // Methods
}