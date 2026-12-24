using System.Globalization;

using Tsundoku.Client.Components;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Components;

/// <summary>
/// Tests the texts of values that can be missing
/// </summary>
public sealed class ValueTextTests
{
    #region Methods

    /// <summary>
    /// A missing or blank text is replaced by the placeholder
    /// </summary>
    /// <param name="text">Text</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData(null, "–")]
    [InlineData("", "–")]
    [InlineData(" ", "–")]
    [InlineData("A-1", "A-1")]
    public void BlankTextIsReplaced(string? text, string expected)
    {
        Assert.Equal(expected, ValueText.GetTextOrPlaceholder(text));
    }

    /// <summary>
    /// A missing date or price is replaced by the placeholder
    /// </summary>
    [Fact]
    public void MissingValuesAreReplaced()
    {
        Assert.Equal("–", ValueText.FormatDate(null));
        Assert.Equal("–", ValueText.FormatPrice(null));
    }

    /// <summary>
    /// Existing dates and prices, also a price of 0, are formatted in the current culture
    /// </summary>
    [Fact]
    public void ExistingValuesAreFormatted()
    {
        var date = new DateOnly(2026, 12, 15);

        Assert.Equal(CultureFormatting.FormatDate(date, CultureInfo.CurrentCulture), ValueText.FormatDate(date));
        Assert.Equal(CultureFormatting.FormatCurrency(7.5m, CultureInfo.CurrentCulture), ValueText.FormatPrice(7.5m));
        Assert.Equal(CultureFormatting.FormatCurrency(0, CultureInfo.CurrentCulture), ValueText.FormatPrice(0));
    }

    #endregion // Methods
}