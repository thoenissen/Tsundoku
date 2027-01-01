using System.Collections.Frozen;
using System.Globalization;
using System.Text.RegularExpressions;

using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Reads the release dates of the sources, which are texts in different forms and often without day or month
/// </summary>
public static partial class MetadataReleaseDateParser
{
    #region Fields

    /// <summary>
    /// English and German names and abbreviations of the months, which are independent of the culture of the process
    /// </summary>
    private static readonly FrozenDictionary<string, int> _months = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                                                                    {
                                                                        ["January"] = 1,
                                                                        ["Januar"] = 1,
                                                                        ["Jan"] = 1,
                                                                        ["February"] = 2,
                                                                        ["Februar"] = 2,
                                                                        ["Feb"] = 2,
                                                                        ["March"] = 3,
                                                                        ["März"] = 3,
                                                                        ["Mar"] = 3,
                                                                        ["Mär"] = 3,
                                                                        ["April"] = 4,
                                                                        ["Apr"] = 4,
                                                                        ["May"] = 5,
                                                                        ["Mai"] = 5,
                                                                        ["June"] = 6,
                                                                        ["Juni"] = 6,
                                                                        ["Jun"] = 6,
                                                                        ["July"] = 7,
                                                                        ["Juli"] = 7,
                                                                        ["Jul"] = 7,
                                                                        ["August"] = 8,
                                                                        ["Aug"] = 8,
                                                                        ["September"] = 9,
                                                                        ["Sept"] = 9,
                                                                        ["Sep"] = 9,
                                                                        ["October"] = 10,
                                                                        ["Oktober"] = 10,
                                                                        ["Oct"] = 10,
                                                                        ["Okt"] = 10,
                                                                        ["November"] = 11,
                                                                        ["Nov"] = 11,
                                                                        ["December"] = 12,
                                                                        ["Dezember"] = 12,
                                                                        ["Dec"] = 12,
                                                                        ["Dez"] = 12
                                                                    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Reads a release date
    /// </summary>
    /// <param name="text">Text of the source, for example <c>2018-07-03</c>, <c>[2020]</c>, <c>August 4th, 2015</c> or <c>Juni 2026</c></param>
    /// <returns>The date without an impossible month or day, or <see langword="null"/> if the form is unknown or the year does not have four digits</returns>
    public static MetadataReleaseDate? Parse(string? text)
    {
        if (text == null)
        {
            return null;
        }

        var value = text.Trim(' ', '[', ']', '(', ')', '.');
        var numeric = NumericExpression().Match(value);

        if (numeric.Success)
        {
            return Create(GetNumber(numeric, "year") ?? 0, GetNumber(numeric, "month"), GetNumber(numeric, "day"));
        }

        var named = NamedExpression().Match(value);

        return named.Success && _months.TryGetValue(named.Groups["month"].Value, out var month)
                   ? Create(GetNumber(named, "year") ?? 0, month, GetNumber(named, "day"))
                   : null;
    }

    /// <summary>
    /// Creates a date from its parts
    /// </summary>
    /// <param name="year">Year</param>
    /// <param name="month">Month, which is dropped together with the day if it is impossible</param>
    /// <param name="day">Day, which is dropped if it is impossible</param>
    /// <returns>The date</returns>
    private static MetadataReleaseDate Create(int year, int? month, int? day)
    {
        if (month is not (>= 1 and <= 12))
        {
            return new MetadataReleaseDate
                   {
                       Year = year
                   };
        }

        return new MetadataReleaseDate
               {
                   Year = year,
                   Month = month,
                   Day = day >= 1 && day <= DateTime.DaysInMonth(year, month.Value)
                             ? day
                             : null
               };
    }

    /// <summary>
    /// Gets a part of the date
    /// </summary>
    /// <param name="match">Match</param>
    /// <param name="group">Name of the group</param>
    /// <returns>The number, or <see langword="null"/> if the text does not contain the part</returns>
    private static int? GetNumber(Match match, string group)
    {
        return match.Groups[group].Success
                   ? int.Parse(match.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture)
                   : null;
    }

    /// <summary>
    /// Matches a year with an optional month and day
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"\A(?<year>(?:19|20)[0-9]{2})(?:-(?<month>[0-9]{1,2})(?:-(?<day>[0-9]{1,2}))?)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex NumericExpression();

    /// <summary>
    /// Matches the name of a month with an optional day and a year
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"\A(?<month>\p{L}+)\.?(?:\s+(?<day>[0-9]{1,2})(?:st|nd|rd|th)?)?,?\s+(?<year>(?:19|20)[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamedExpression();

    #endregion // Methods
}