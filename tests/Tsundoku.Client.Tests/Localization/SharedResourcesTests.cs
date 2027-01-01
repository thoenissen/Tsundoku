using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Settings;
using Tsundoku.Shared.Features.Setup;
using Tsundoku.Shared.Features.Volumes;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Localization;

/// <summary>
/// Tests that every localized text exists in all supported languages
/// </summary>
public sealed partial class SharedResourcesTests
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
    /// Every reason of a rejected setup request has a text, which the setup wizard resolves by the name of the reason
    /// </summary>
    [Fact]
    public void EverySetupErrorHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<SetupError>()
                          .Select(error => $"Setup.Error.{error}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every reason of rejected system settings has a text, which the system settings page resolves by the name of the reason
    /// </summary>
    [Fact]
    public void EverySystemSettingsErrorHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<SystemSettingsError>()
                          .Select(error => $"SystemSettings.Error.{error}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every format of a search result has a text, which is resolved by the name of the format
    /// </summary>
    [Fact]
    public void EveryAniListFormatHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<AniListMediaFormat>()
                          .Select(format => $"AniList.Format.{format}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every language of an edition has a text, which is resolved by the name of the language
    /// </summary>
    [Fact]
    public void EveryEditionLanguageHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<EditionLanguage>()
                          .Select(language => $"EditionLanguage.{language}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every status of a volume has a text, which is resolved by the name of the status
    /// </summary>
    [Fact]
    public void EveryVolumeStatusHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<VolumeStatus>()
                          .Select(status => $"VolumeStatus.{status}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every read state of a volume has a text, which is resolved by the name of the state
    /// </summary>
    [Fact]
    public void EveryReadStateHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<ReadState>()
                          .Select(state => $"ReadState.{state}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every outcome of a manual synchronization has a text, which is resolved by the name of the outcome
    /// </summary>
    [Fact]
    public void EveryProgressSyncStatusHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<ProgressSyncStatus>()
                          .Select(status => $"AniListLink.Sync.{status}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every state of an order has a text, which is resolved by the name of the state
    /// </summary>
    [Fact]
    public void EveryOrderStateHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<OrderState>()
                          .Select(state => $"OrderState.{state}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every type of a series has a text, which is resolved by the name of the type
    /// </summary>
    [Fact]
    public void EverySeriesTypeHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<SeriesType>()
                          .Select(type => $"SeriesType.{type}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every publication status of a series has a text, which is resolved by the name of the status
    /// </summary>
    [Fact]
    public void EveryPublicationStatusHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<PublicationStatus>()
                          .Select(status => $"PublicationStatus.{status}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every failure of the barcode scanner has a text, which the scanner resolves by the name of the state
    /// </summary>
    [Fact]
    public void EveryScannerFailureHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<BarcodeScannerState>()
                          .Except([BarcodeScannerState.Idle, BarcodeScannerState.Starting, BarcodeScannerState.Running])
                          .Select(state => $"Scanner.Error.{state}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every scan mode has a text, which is resolved by the name of the mode
    /// </summary>
    [Fact]
    public void EveryScanModeHasText()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = Enum.GetValues<ScanMode>()
                          .Select(mode => $"ScanMode.{mode}")
                          .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every supported culture has a name in the language selection
    /// </summary>
    [Fact]
    public void EverySupportedCultureHasName()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var missing = SupportedCultures.All
                                       .Select(culture => $"Settings.Language.{culture}")
                                       .Where(key => english.ContainsKey(key) == false);

        Assert.Empty(missing);
    }

    /// <summary>
    /// Every key used literally with the localizer in the components of the client exists
    /// </summary>
    [Fact]
    public void KeysUsedInComponentsExist()
    {
        var english = LoadTexts(CultureInfo.InvariantCulture);
        var files = Directory.EnumerateFiles(RepositoryPaths.ClientSourceDirectory, "*.razor*", SearchOption.AllDirectories)
                             .Where(file => file.EndsWith(".razor", StringComparison.Ordinal) || file.EndsWith(".razor.cs", StringComparison.Ordinal))
                             .Where(file => file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) == false
                                            && file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) == false)
                             .ToList();

        var keys = files.SelectMany(file => LocalizerKeyPattern().Matches(File.ReadAllText(file))
                                                                 .Select(match => match.Groups["key"].Value))
                        .Distinct(StringComparer.Ordinal)
                        .ToList();

        Assert.NotEmpty(files);
        Assert.Contains("Navigation.Settings", keys);
        Assert.Empty(keys.Where(key => english.ContainsKey(key) == false).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Pattern of a literal key passed to the localizer, for example <c>L["Common.Loading"]</c> or <c>Localizer["Common.Loading", value]</c>
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex("""\b(?:L|Localizer)\[\s*"(?<key>[^"]+)"\s*[,\]]""")]
    private static partial Regex LocalizerKeyPattern();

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