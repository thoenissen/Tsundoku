using System.Globalization;

using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Volumes;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests the conversion of the values entered to edit a volume
/// </summary>
public sealed class VolumeInputTests
{
    #region Methods

    /// <summary>
    /// Comma and point are both decimal separators
    /// </summary>
    /// <param name="text">Entered text</param>
    [Theory]
    [InlineData("2,5")]
    [InlineData("2.5")]
    [InlineData(" 2.50 ")]
    public void DecimalSeparatorDoesNotDependOnCulture(string text)
    {
        var defaultCulture = CultureInfo.CurrentCulture;

        try
        {
            foreach (var culture in new[] { SupportedCultures.German, SupportedCultures.English })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

                var input = new VolumeInput
                            {
                                Number = text,
                                ListPrice = text
                            };

                Assert.Equal((2.5m, 2.5m), (input.ParseNumber(), input.ParseListPrice()));
                Assert.True(input.IsValid);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = defaultCulture;
        }
    }

    /// <summary>
    /// A number is required and cannot be negative or contain group separators
    /// </summary>
    /// <param name="text">Entered text</param>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("-1")]
    [InlineData("one")]
    [InlineData("1.234,50")]
    public void InvalidNumberIsReported(string? text)
    {
        var input = new VolumeInput
                    {
                        Number = text
                    };

        Assert.Null(input.ParseNumber());
        Assert.False(input.IsNumberValid);
        Assert.False(input.IsValid);
    }

    /// <summary>
    /// A list price is optional and must be storable as entered
    /// </summary>
    /// <param name="text">Entered text</param>
    /// <param name="isValid">Whether the text is valid</param>
    [Theory]
    [InlineData("", true)]
    [InlineData("0", true)]
    [InlineData("7,50", true)]
    [InlineData("99999999.99", true)]
    [InlineData("100000000", false)]
    [InlineData("1.000", false)]
    [InlineData("7.505", false)]
    [InlineData("-1", false)]
    [InlineData("cheap", false)]
    [InlineData("1.234,50", false)]
    public void ListPriceIsChecked(string text, bool isValid)
    {
        var input = new VolumeInput
                    {
                        Number = "1",
                        ListPrice = text
                    };

        Assert.Equal((isValid, isValid), (input.IsListPriceValid, input.IsValid));
        Assert.Equal(isValid && text.Length > 0, input.ParseListPrice() != null);
    }

    /// <summary>
    /// Separators of an ISBN are removed, and typing errors are reported
    /// </summary>
    /// <param name="text">Entered text</param>
    /// <param name="expected">ISBN to store</param>
    /// <param name="isValid">Whether the ISBN is valid</param>
    [Theory]
    [InlineData("978-3-551-79001-9", "9783551790019", true)]
    [InlineData(" 978 3 551 79001 9 ", "9783551790019", true)]
    [InlineData("978\u20113\u2011551\u201179001\u20119", "9783551790019", true)]
    [InlineData("978-3-551-79001-8", "9783551790018", false)]
    [InlineData("3551790012", "3551790012", false)]
    public void IsbnIsNormalized(string text, string expected, bool isValid)
    {
        var input = new VolumeInput
                    {
                        Number = "1",
                        Isbn = text
                    };

        Assert.Equal(expected, input.ParseIsbn());
        Assert.Equal((isValid, isValid), (input.IsIsbnValid, input.IsValid));
    }

    /// <summary>
    /// Optional texts left blank are missing values
    /// </summary>
    /// <param name="text">Entered text</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankTextsAreMissingValues(string? text)
    {
        var input = new VolumeInput
                    {
                        Number = "1",
                        Label = text,
                        Isbn = text,
                        ListPrice = text
                    };

        Assert.True(input.IsValid);
        Assert.Equal((null, null, null), (input.ParseLabel(), input.ParseIsbn(), input.ParseListPrice()));
    }

    /// <summary>
    /// The length of a label is checked without the surrounding whitespace, which is not stored
    /// </summary>
    [Fact]
    public void LabelIsTrimmedAndLimited()
    {
        var label = new string('a', VolumeLimits.LabelLength);
        var input = new VolumeInput
                    {
                        Number = "1",
                        Label = $" {label} "
                    };

        Assert.Equal(label, input.ParseLabel());
        Assert.True(input.IsValid);

        input.Label = label + "a";

        Assert.False(input.IsLabelValid);
        Assert.False(input.IsValid);
    }

    /// <summary>
    /// Saving without a change keeps every value
    /// </summary>
    /// <param name="culture">Culture of the user interface</param>
    [Theory]
    [InlineData(SupportedCultures.German)]
    [InlineData(SupportedCultures.English)]
    public void UnchangedInputKeepsValues(string culture)
    {
        var volume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries()), 1234.5m, SyncTestData.Isbn) with
                                                                                                                                    {
                                                                                                                                        Label = "Label",
                                                                                                                                        ReleaseDate = new DateOnly(2026, 12, 15),
                                                                                                                                        ListPrice = 1234.5m
                                                                                                                                    };

        var command = VolumeCommands.Update(volume, VolumeInput.FromVolume(volume, CultureInfo.GetCultureInfo(culture)));

        Assert.Equal((volume.Number, volume.Label, volume.Isbn, volume.ReleaseDate, volume.ListPrice), (command.Number, command.Label, command.Isbn, command.ReleaseDate, command.ListPrice));
    }

    #endregion // Methods
}