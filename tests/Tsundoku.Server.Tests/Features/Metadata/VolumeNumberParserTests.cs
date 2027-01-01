using Tsundoku.Server.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests reading the number from the designation of a volume
/// </summary>
public sealed class VolumeNumberParserTests
{
    #region Methods

    /// <summary>
    /// The number is read regardless of the text around it
    /// </summary>
    /// <param name="designation">Designation</param>
    /// <param name="expected">Expected number</param>
    [Theory]
    [InlineData("04", 4)]
    [InlineData("Vol. 6.", 6)]
    [InlineData("[Band 2,5]", 2.5)]
    [InlineData("9. Buch", 9)]
    [InlineData("Bd.29.2022", 29)]
    [InlineData("26. / [Textbearb.: 2 Personen]", 26)]
    public void NumberIsRead(string designation, double expected)
    {
        Assert.Equal((decimal)expected, VolumeNumberParser.Parse(designation));
    }

    /// <summary>
    /// A designation of several volumes or without a number gives none
    /// </summary>
    /// <param name="designation">Designation</param>
    [Theory]
    [InlineData("1-8")]
    [InlineData("Bd. 1. – 3.")]
    [InlineData("1+2")]
    [InlineData("1 & 2")]
    [InlineData("1 und 2")]
    [InlineData("Bd. 1-Bd. 3")]
    [InlineData("Vol. 1, Vol. 2")]
    [InlineData("Sonderband")]
    public void NoNumberIsInvented(string designation)
    {
        Assert.Null(VolumeNumberParser.Parse(designation));
    }

    #endregion // Methods
}