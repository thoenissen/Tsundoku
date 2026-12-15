using System.Globalization;

using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Localization;

/// <summary>
/// Tests the culture-aware formatting of dates and amounts
/// </summary>
public sealed class CultureFormattingTests
{
    #region Methods

    /// <summary>
    /// Amounts are always shown in euros, formatted per culture
    /// </summary>
    /// <param name="culture">Culture</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData(SupportedCultures.English, "€1,234.50")]
    [InlineData(SupportedCultures.German, "1.234,50 €")]
    public void CurrencyIsFormattedInEuros(string culture, string expected)
    {
        var formatted = CultureFormatting.FormatCurrency(1234.5m, CultureInfo.GetCultureInfo(culture));

        Assert.Equal(expected, formatted.Replace('\u00A0', ' '));
    }

    /// <summary>
    /// Dates use the short date pattern of the culture
    /// </summary>
    /// <param name="culture">Culture</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData(SupportedCultures.English, "3/14/2026")]
    [InlineData(SupportedCultures.German, "14.03.2026")]
    public void DateUsesShortPattern(string culture, string expected)
    {
        Assert.Equal(expected, CultureFormatting.FormatDate(new DateOnly(2026, 3, 14), CultureInfo.GetCultureInfo(culture)));
    }

    #endregion // Methods
}