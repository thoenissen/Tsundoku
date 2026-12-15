using System.Collections;
using System.Globalization;
using System.Resources;

using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Localization;

/// <summary>
/// Tests that every localized text exists in all supported languages
/// </summary>
public sealed class SharedResourcesTests
{
    #region Methods

    /// <summary>
    /// Every key exists in English and German, and no text is empty
    /// </summary>
    [Fact]
    public void EveryKeyExistsInAllLanguages()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var german = LoadTexts(CultureInfo.GetCultureInfo(SupportedCultures.German));

        Assert.NotEmpty(english);
        Assert.Empty(english.Keys.Except(german.Keys).Order(StringComparer.Ordinal));
        Assert.Empty(german.Keys.Except(english.Keys).Order(StringComparer.Ordinal));
        Assert.All(english.Concat(german), text => Assert.False(string.IsNullOrWhiteSpace(text.Value), text.Key));
    }

    /// <summary>
    /// Texts with placeholders use the same placeholders in every language
    /// </summary>
    [Fact]
    public void PlaceholdersMatchInAllLanguages()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var german = LoadTexts(CultureInfo.GetCultureInfo(SupportedCultures.German));

        Assert.All(english, text => Assert.Equal(CountPlaceholders(text.Value), CountPlaceholders(german[text.Key])));
    }

    /// <summary>
    /// The German texts are returned for the German culture
    /// </summary>
    [Fact]
    public void GermanTextsAreResolved()
    {
        var resources = CreateResourceManager();

        Assert.Equal("Settings", resources.GetString("Navigation.Settings", CultureInfo.GetCultureInfo(SupportedCultures.English)));
        Assert.Equal("Einstellungen", resources.GetString("Navigation.Settings", CultureInfo.GetCultureInfo(SupportedCultures.German)));
        Assert.Equal("Einstellungen", resources.GetString("Navigation.Settings", CultureInfo.GetCultureInfo("de-AT")));
    }

    /// <summary>
    /// Loads all texts of exactly one culture, without falling back to the parent culture
    /// </summary>
    /// <param name="culture">Culture; the invariant culture loads the default (English) texts</param>
    /// <returns>The texts by key</returns>
    private static Dictionary<string, string> LoadTexts(CultureInfo culture)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var resourceSet = CreateResourceManager().GetResourceSet(culture, true, false) ?? throw new InvalidOperationException($"No resources exist for the culture '{culture.Name}'.");

        foreach (DictionaryEntry entry in resourceSet)
        {
            texts[(string)entry.Key] = entry.Value as string ?? string.Empty;
        }

        return texts;
    }

    /// <summary>
    /// Counts the distinct placeholders of a composite format string
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>The number of distinct placeholders</returns>
    private static int CountPlaceholders(string text)
    {
        return System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+\}")
                                                   .Select(match => match.Value)
                                                   .Distinct(StringComparer.Ordinal)
                                                   .Count();
    }

    /// <summary>
    /// Creates the resource manager of the shared texts
    /// </summary>
    /// <returns>The resource manager</returns>
    private static ResourceManager CreateResourceManager()
    {
        return new ResourceManager(typeof(SharedResources).FullName!, typeof(SharedResources).Assembly);
    }

    #endregion // Methods
}