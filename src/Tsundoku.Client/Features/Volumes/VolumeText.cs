using System.Globalization;

using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Formats the number and the label of a volume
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

    #endregion // Methods
}