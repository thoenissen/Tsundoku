using Tsundoku.Client.Features.Series;
using Tsundoku.Shared.Features.Series;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the check of the values entered for a series
/// </summary>
public sealed class SeriesInputTests
{
    #region Methods

    /// <summary>
    /// The main title must be present, the other titles can be missing
    /// </summary>
    /// <param name="title">Entered title</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void OnlyMainTitleIsRequired(string? title)
    {
        var input = CreateInput();

        input.TitleEnglish = title;
        input.TitleNative = title;

        Assert.True(input.IsValid);

        input.TitleRomaji = title;

        Assert.False(input.IsTitleRomajiValid);
        Assert.False(input.IsValid);
    }

    /// <summary>
    /// Every title can have the maximum length without the surrounding whitespace, but not more
    /// </summary>
    [Fact]
    public void TitleLengthsAreLimited()
    {
        var longest = $" {new string('a', SeriesLimits.TitleLength)} ";
        var tooLong = new string('a', SeriesLimits.TitleLength + 1);
        var input = CreateInput();

        input.TitleRomaji = longest;
        input.TitleEnglish = longest;
        input.TitleNative = longest;

        Assert.True(input.IsValid);

        input.TitleRomaji = tooLong;

        Assert.Equal((false, true, true, false), (input.IsTitleRomajiValid, input.IsTitleEnglishValid, input.IsTitleNativeValid, input.IsValid));

        input.TitleRomaji = longest;
        input.TitleEnglish = tooLong;

        Assert.Equal((true, false, true, false), (input.IsTitleRomajiValid, input.IsTitleEnglishValid, input.IsTitleNativeValid, input.IsValid));

        input.TitleEnglish = longest;
        input.TitleNative = tooLong;

        Assert.Equal((true, true, false, false), (input.IsTitleRomajiValid, input.IsTitleEnglishValid, input.IsTitleNativeValid, input.IsValid));
    }

    /// <summary>
    /// The number of volumes is unknown or a whole number of 0 or more
    /// </summary>
    /// <param name="text">Entered text</param>
    /// <param name="isValid">Whether the text is valid</param>
    /// <param name="expected">Expected number</param>
    [Theory]
    [InlineData(null, true, null)]
    [InlineData("  ", true, null)]
    [InlineData("0", true, 0)]
    [InlineData(" 12 ", true, 12)]
    [InlineData("-1", false, null)]
    [InlineData("1.5", false, null)]
    [InlineData("1,5", false, null)]
    [InlineData("twelve", false, null)]
    [InlineData("2147483648", false, null)]
    public void VolumeCountIsBlankOrWholeNumber(string? text, bool isValid, int? expected)
    {
        var input = CreateInput();

        input.VolumeCount = text;

        Assert.Equal((isValid, isValid, expected), (input.IsVolumeCountValid, input.IsValid, input.ParseVolumeCount()));
    }

    /// <summary>
    /// Creates a valid input
    /// </summary>
    /// <returns>The input</returns>
    private static SeriesInput CreateInput()
    {
        return new SeriesInput
               {
                   TitleRomaji = "Title"
               };
    }

    #endregion // Methods
}