using System.Text.RegularExpressions;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Splits the title of a volume into the title of the series and the number of the volume
/// </summary>
/// <remarks>
/// This is a heuristic: a title does not tell whether a number at its end belongs to the name of the series.
/// </remarks>
public static partial class VolumeTitleParser
{
    #region Constants

    /// <summary>
    /// Pattern of the word in front of the number of a volume, including the first digit as a condition
    /// </summary>
    private const string MarkerPattern = @"\b(?:band|bd\.?|vol\.?|volume)\s*(?=[0-9])";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Characters between the title of the series and the number
    /// </summary>
    private static readonly char[] _separators = [' ', ',', ';', ':', '.', '-', '–', '—', '/', '|', '#'];

    /// <summary>
    /// Characters between the title of the series and the number, including the opening brackets around the number
    /// </summary>
    private static readonly char[] _separatorsAndBrackets = [.. _separators, '(', '['];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Reads series and number
    /// </summary>
    /// <param name="title">Title</param>
    /// <param name="subtitle">Subtitle, or <see langword="null"/> if the source has none</param>
    /// <returns>Series and number, or <see langword="null"/> if the title contains no number or names several volumes</returns>
    /// <remarks>
    /// A number marked as a volume, for example with <c>Vol.</c>, is preferred to a number at the end of the title, which can belong to the name of the series.
    /// Text in front of a number in the subtitle stays part of the series, because it can name a spin-off.
    /// </remarks>
    public static VolumeTitle? Parse(string title, string? subtitle)
    {
        if (SetExpression().IsMatch($"{title}: {subtitle}"))
        {
            return null;
        }

        var marker = MarkerExpression().Match(title);

        if (marker.Success)
        {
            return Create(title[..marker.Index], title[(marker.Index + marker.Length)..]);
        }

        if (subtitle != null)
        {
            marker = MarkerExpression().Match(subtitle);

            if (marker.Success)
            {
                var addition = subtitle[..marker.Index].TrimStart(_separators)
                                                       .TrimEnd(_separatorsAndBrackets);

                return Create(addition.Length == 0
                                  ? title
                                  : $"{title.TrimEnd(_separatorsAndBrackets)}: {addition}",
                              subtitle[(marker.Index + marker.Length)..]);
            }
        }

        var end = EndExpression().Match(title);

        return end.Success && RangeStartExpression().IsMatch(end.Groups["series"].Value) == false
                   ? Create(end.Groups["series"].Value, end.Groups["number"].Value)
                   : null;
    }

    /// <summary>
    /// Creates the result
    /// </summary>
    /// <param name="series">Title of the series, which can end with separators</param>
    /// <param name="designation">Text beginning with the number</param>
    /// <returns>The result, or <see langword="null"/> if the text names several volumes or nothing is left of the title</returns>
    private static VolumeTitle? Create(string series, string designation)
    {
        var seriesTitle = series.TrimEnd(_separatorsAndBrackets);
        var number = VolumeNumberParser.Parse(designation);

        return seriesTitle.Length == 0 || number == null
                   ? null
                   : new VolumeTitle
                     {
                         SeriesTitle = seriesTitle,
                         VolumeNumber = number.Value
                     };
    }

    /// <summary>
    /// Matches the words naming a set of volumes
    /// </summary>
    /// <returns>The regular expression</returns>
    /// <remarks>
    /// The word <c>Box</c> directly in front of a marked number belongs to the name of the series, for example in <c>Blue Box, Vol. 1</c>.
    /// </remarks>
    [GeneratedRegex(@"(?:schuber|sammelbox|\b(?:box(?![ ,;:.\-–—/|#(\[]*" + MarkerPattern + @")|boxset|bundle))\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SetExpression();

    /// <summary>
    /// Matches the word in front of the number of a volume
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(MarkerPattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex MarkerExpression();

    /// <summary>
    /// Matches a title ending with a number of up to three digits; longer numbers are usually years
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"^(?<series>.+?)\s+[#(\[]*(?<number>[0-9]{1,3}(?:[.,][0-9])?)[)\]]*\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex EndExpression();

    /// <summary>
    /// Matches a text ending with the beginning of a range or list of numbers
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"[0-9]\.?\s*(?:[-–—+&/,]|\b(?:bis|und|to|and))\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RangeStartExpression();

    #endregion // Methods
}