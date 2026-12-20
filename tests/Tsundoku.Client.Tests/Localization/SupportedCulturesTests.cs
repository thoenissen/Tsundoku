using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Localization;

/// <summary>
/// Tests the mapping of culture names to the supported cultures
/// </summary>
public sealed class SupportedCulturesTests
{
    #region Methods

    /// <summary>
    /// Regional cultures map to the supported culture of their language
    /// </summary>
    /// <param name="name">Culture name</param>
    /// <param name="expected">Expected supported culture</param>
    [Theory]
    [InlineData("en", SupportedCultures.English)]
    [InlineData("en-GB", SupportedCultures.English)]
    [InlineData("de", SupportedCultures.German)]
    [InlineData("de-AT", SupportedCultures.German)]
    [InlineData("DE_ch", SupportedCultures.German)]
    public void RegionalCultureMapsToLanguage(string name, string expected)
    {
        Assert.Equal(expected, SupportedCultures.Match(name));
        Assert.Equal(expected, SupportedCultures.Resolve(name));
    }

    /// <summary>
    /// Unsupported or missing cultures fall back to English
    /// </summary>
    /// <param name="name">Culture name</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("fr-FR")]
    [InlineData("ja")]
    public void UnsupportedCultureFallsBackToDefault(string? name)
    {
        Assert.Null(SupportedCultures.Match(name));
        Assert.Equal(SupportedCultures.Default, SupportedCultures.Resolve(name));
        Assert.Equal(SupportedCultures.English, SupportedCultures.GetCulture(name).Name);
    }

    /// <summary>
    /// The first culture name with a supported language wins
    /// </summary>
    [Fact]
    public void FirstSupportedCultureIsMatched()
    {
        Assert.Equal(SupportedCultures.German, SupportedCultures.MatchFirst(["fr-FR", null, "de-CH", "en"]));
        Assert.Equal(SupportedCultures.English, SupportedCultures.MatchFirst(["en-GB", "de"]));
        Assert.Null(SupportedCultures.MatchFirst(["fr", "ja"]));
        Assert.Null(SupportedCultures.MatchFirst([]));
    }

    /// <summary>
    /// Only the exact names of the supported cultures are supported
    /// </summary>
    [Fact]
    public void OnlyExactNamesAreSupported()
    {
        Assert.True(SupportedCultures.IsSupported("en"));
        Assert.True(SupportedCultures.IsSupported("de"));
        Assert.False(SupportedCultures.IsSupported("de-DE"));
        Assert.False(SupportedCultures.IsSupported(null));
        Assert.Equal(["en", "de"], SupportedCultures.All);
    }

    #endregion // Methods
}