using System.Globalization;
using System.Text.RegularExpressions;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Reads the number of a volume from its designation, for example <c>Bd. 3</c>
/// </summary>
public static partial class VolumeNumberParser
{
    #region Methods

    /// <summary>
    /// Reads the first number of a designation
    /// </summary>
    /// <param name="designation">Designation; a statement behind <c> /</c> is ignored</param>
    /// <returns>The number, or <see langword="null"/> if the designation contains none or names several volumes, for example <c>1-8</c></returns>
    public static decimal? Parse(string designation)
    {
        var statement = designation.IndexOf(" /", StringComparison.Ordinal);
        var match = NumberExpression().Match(statement < 0
                                                 ? designation
                                                 : designation[..statement]);

        if (match.Success == false
            || match.Groups["others"].Success)
        {
            return null;
        }

        return decimal.TryParse(match.Groups["number"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                   ? number
                   : null;
    }

    /// <summary>
    /// Matches the first number with at most one decimal, and the beginning of a range or list behind it
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"(?<number>[0-9]+(?:[.,][0-9](?![0-9]))?)(?<others>\.?\s*(?:(?:[-–—+&/]|(?:bis|und|to|and)\b)\s*[0-9]|,\s+[0-9]{1,3}(?![0-9])))?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex NumberExpression();

    #endregion // Methods
}