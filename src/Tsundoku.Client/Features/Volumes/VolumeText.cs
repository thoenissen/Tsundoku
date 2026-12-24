using System.Globalization;

using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Formats the number and the label of a volume and converts entered numbers and prices
/// </summary>
public static class VolumeText
{
    #region Methods

    /// <summary>
    /// Formats the number of a volume
    /// </summary>
    /// <param name="number">Number</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    /// <returns>The number without trailing zeros</returns>
    public static string FormatNumber(decimal number, CultureInfo culture)
    {
        return number.ToString("0.############################", culture);
    }

    /// <summary>
    /// Gets the text that stands for a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    /// <returns>The label, or the number if there is no label</returns>
    public static string GetLabelOrNumber(VolumeDto volume, CultureInfo culture)
    {
        return string.IsNullOrWhiteSpace(volume.Label)
                   ? FormatNumber(volume.Number, culture)
                   : volume.Label;
    }

    /// <summary>
    /// Converts a text to a number
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>The number, or <see langword="null"/> if the text is no number of 0 or more</returns>
    /// <remarks>
    /// Comma and point are decimal separators in every language, and group separators are not accepted. The rules of the German culture
    /// would silently read <c>2.5</c> as 25.
    /// </remarks>
    public static decimal? ParseNumber(string? text)
    {
        return decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                   ? number
                   : null;
    }

    /// <summary>
    /// Converts a text to the list price of a volume or the price of an order item
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>The amount, or <see langword="null"/> if the text is blank or no allowed amount</returns>
    /// <remarks>
    /// The entered decimals are counted, including zeros, so that a thousands separator is reported: <c>1.000</c> would otherwise be
    /// stored as 1.
    /// </remarks>
    public static decimal? ParsePrice(string? text)
    {
        return ParseNumber(text) is { Scale: <= VolumeLimits.ListPriceScale } amount
               && amount <= VolumeLimits.MaxListPrice
                   ? amount
                   : null;
    }

    #endregion // Methods
}