using Tsundoku.Server.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests splitting the title of a volume into series and number
/// </summary>
public sealed class VolumeTitleParserTests
{
    #region Methods

    /// <summary>
    /// A number marked as a volume is found at any position, and the separators are removed from the series
    /// </summary>
    /// <param name="title">Title</param>
    /// <param name="series">Expected title of the series</param>
    /// <param name="number">Expected number</param>
    [Theory]
    [InlineData("My Hero Academia, Vol. 1", "My Hero Academia", 1)]
    [InlineData("Kaiju No. 8 – Band 15 mit Dekorama", "Kaiju No. 8", 15)]
    [InlineData("Witch Hat Atelier, Volume 1 (comic)", "Witch Hat Atelier", 1)]
    [InlineData("Ex-Arm (Bd. 04)", "Ex-Arm", 4)]
    [InlineData("Blue Box, Vol. 1", "Blue Box", 1)]
    [InlineData("Blue Box (Band 12)", "Blue Box", 12)]
    public void MarkedNumberIsRead(string title, string series, double number)
    {
        AssertVolume(series, number, VolumeTitleParser.Parse(title, null));
    }

    /// <summary>
    /// Without a mark the number at the end of the title is used
    /// </summary>
    /// <param name="title">Title</param>
    /// <param name="series">Expected title of the series</param>
    /// <param name="number">Expected number</param>
    [Theory]
    [InlineData("Chainsaw Man 24", "Chainsaw Man", 24)]
    [InlineData("SPY 2.5", "SPY", 2.5)]
    [InlineData("20th Century Boys #3", "20th Century Boys", 3)]
    [InlineData("Ex-Arm - 4", "Ex-Arm", 4)]
    public void NumberAtEndIsRead(string title, string series, double number)
    {
        AssertVolume(series, number, VolumeTitleParser.Parse(title, null));
    }

    /// <summary>
    /// Titles of several volumes, years and titles without a number give nothing
    /// </summary>
    /// <param name="title">Title</param>
    [Theory]
    [InlineData("Chainsaw Man Schuber mit Band 12-24")]
    [InlineData("Chainsaw Man Sammelschuber mit Band 24")]
    [InlineData("Chainsaw Man Sammelbox, Band 24")]
    [InlineData("Chainsaw Man Bundle, Vol. 1")]
    [InlineData("Chainsaw Man Box mit Band 24")]
    [InlineData("One Piece Box 3")]
    [InlineData("One Piece Box Set, Vol. 1")]
    [InlineData("One Piece Box-Set, Vol. 1")]
    [InlineData("One Piece Boxset, Vol. 1")]
    [InlineData("Blue Box, Vol. 1-3")]
    [InlineData("Blue Box, Vol. 1 Box Set")]
    [InlineData("Blood Lad, Vol. 1-3")]
    [InlineData("Blood Lad 1 - 3")]
    [InlineData("Abby Band 1 und Band 2")]
    [InlineData("One Piece Box: Band 1 + Band 2")]
    [InlineData("Manga Kalender 2020")]
    [InlineData("Band 3")]
    [InlineData("Abenteuer auf der Insel Gottes")]
    public void NoVolumeIsInvented(string title)
    {
        Assert.Null(VolumeTitleParser.Parse(title, null));
    }

    /// <summary>
    /// With the number in the subtitle, the text in front of it stays part of the series
    /// </summary>
    /// <param name="title">Title</param>
    /// <param name="subtitle">Subtitle</param>
    /// <param name="series">Expected title of the series</param>
    /// <param name="number">Expected number</param>
    [Theory]
    [InlineData("Bungo Stray Dogs", "Beast, Vol. 4", "Bungo Stray Dogs: Beast", 4)]
    [InlineData("Blood Lad", "Vol. 4", "Blood Lad", 4)]
    [InlineData("Kaiju No. 8", "Volume 3", "Kaiju No. 8", 3)]
    [InlineData("Blue Box", "Vol. 1", "Blue Box", 1)]
    public void NumberInSubtitleIsRead(string title, string subtitle, string series, double number)
    {
        AssertVolume(series, number, VolumeTitleParser.Parse(title, subtitle));
    }

    /// <summary>
    /// A number in the subtitle that is not marked as a volume is not used, and a set is also recognized by its subtitle
    /// </summary>
    /// <param name="subtitle">Subtitle</param>
    [Theory]
    [InlineData("The Top 10")]
    [InlineData("Box Set with Volume 1")]
    public void OtherSubtitleGivesNoNumber(string subtitle)
    {
        Assert.Null(VolumeTitleParser.Parse("Blood Lad", subtitle));
    }

    /// <summary>
    /// Asserts the result
    /// </summary>
    /// <param name="series">Expected title of the series</param>
    /// <param name="number">Expected number</param>
    /// <param name="actual">Result</param>
    private static void AssertVolume(string series, double number, VolumeTitle? actual)
    {
        Assert.Equal(new VolumeTitle
                     {
                         SeriesTitle = series,
                         VolumeNumber = (decimal)number
                     },
                     actual);
    }

    #endregion // Methods
}