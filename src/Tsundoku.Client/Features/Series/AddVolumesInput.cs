using System.Globalization;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Range of volumes entered to add several volumes to an edition
/// </summary>
/// <remarks>
/// The texts are kept as entered, so that a text that is no number is reported instead of replaced by the previous number.
/// </remarks>
public sealed class AddVolumesInput
{
    #region Properties

    /// <summary>
    /// Entered number of the first volume
    /// </summary>
    public string? From { get; set; }

    /// <summary>
    /// Entered number of the last volume
    /// </summary>
    public string? To { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Converts the texts to the numbers of the range
    /// </summary>
    /// <returns>The numbers, or <see langword="null"/> if the texts are no allowed range</returns>
    public IReadOnlyList<decimal>? ParseNumbers()
    {
        if (int.TryParse(From, NumberStyles.Integer, CultureInfo.InvariantCulture, out var from) == false
            || int.TryParse(To, NumberStyles.Integer, CultureInfo.InvariantCulture, out var to) == false
            || from < 0
            || to < from

            // Both numbers are not negative, so the difference cannot overflow, unlike the number of volumes.
            || to - from >= EditionInput.MaxVolumeCount)
        {
            return null;
        }

        return Enumerable.Range(from, to - from + 1)
                         .Select(number => (decimal)number)
                         .ToList();
    }

    #endregion // Methods
}