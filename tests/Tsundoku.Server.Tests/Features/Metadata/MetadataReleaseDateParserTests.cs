using System.Globalization;

using Tsundoku.Server.Features.Metadata;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests reading the release dates of the sources
/// </summary>
public sealed class MetadataReleaseDateParserTests
{
    #region Methods

    /// <summary>
    /// The forms used by the sources are read without inventing a missing month or day
    /// </summary>
    /// <param name="text">Text of the source</param>
    /// <param name="year">Expected year</param>
    /// <param name="month">Expected month</param>
    /// <param name="day">Expected day</param>
    [Theory]
    [InlineData("2018-07-03", 2018, 7, 3)]
    [InlineData("2018-07", 2018, 7, null)]
    [InlineData("2018", 2018, null, null)]
    [InlineData("[2020]", 2020, null, null)]
    [InlineData("(2005)", 2005, null, null)]
    [InlineData("June 2003", 2003, 6, null)]
    [InlineData("August 4th, 2015", 2015, 8, 4)]
    [InlineData("Jul 03, 2018", 2018, 7, 3)]
    [InlineData("März 2026", 2026, 3, null)]
    public void DateIsRead(string text, int year, int? month, int? day)
    {
        AssertDate(year, month, day, MetadataReleaseDateParser.Parse(text));
    }

    /// <summary>
    /// An impossible month or day is dropped
    /// </summary>
    /// <param name="text">Text of the source</param>
    /// <param name="month">Expected month</param>
    [Theory]
    [InlineData("2018-13-01", null)]
    [InlineData("2018-00", null)]
    [InlineData("2018-02-30", 2)]
    public void ImpossiblePartIsDropped(string text, int? month)
    {
        AssertDate(2018, month, null, MetadataReleaseDateParser.Parse(text));
    }

    /// <summary>
    /// Any other text gives no date
    /// </summary>
    /// <param name="text">Text of the source</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("23")]
    [InlineData("9999")]
    [InlineData("Herbst 2026")]
    public void UnknownFormGivesNoDate(string? text)
    {
        Assert.Null(MetadataReleaseDateParser.Parse(text));
    }

    /// <summary>
    /// The language of the process has no influence
    /// </summary>
    /// <param name="text">Text of the source</param>
    /// <param name="month">Expected month</param>
    [Theory]
    [InlineData("October 2026", 10)]
    [InlineData("Oktober 2026", 10)]
    public void CultureIsIgnored(string text, int month)
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de");

            AssertDate(2026, month, null, MetadataReleaseDateParser.Parse(text));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>
    /// Asserts a date
    /// </summary>
    /// <param name="year">Expected year</param>
    /// <param name="month">Expected month</param>
    /// <param name="day">Expected day</param>
    /// <param name="actual">Date</param>
    private static void AssertDate(int year, int? month, int? day, MetadataReleaseDate? actual)
    {
        Assert.Equal(new MetadataReleaseDate
                     {
                         Year = year,
                         Month = month,
                         Day = day
                     },
                     actual);
    }

    #endregion // Methods
}