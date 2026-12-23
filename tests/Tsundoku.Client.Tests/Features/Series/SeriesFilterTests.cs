using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the search and the filters of the overview
/// </summary>
public sealed class SeriesFilterTests
{
    #region Fields

    /// <summary>
    /// Filter under test
    /// </summary>
    private readonly SeriesFilter _filter = new();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Without criteria every series matches, also one without editions
    /// </summary>
    /// <param name="text">Search text</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyFilterMatchesEverySeries(string? text)
    {
        _filter.Text = text;

        Assert.True(_filter.Matches(CreateEntry()));
        Assert.True(_filter.Matches(CreateEntry(CreateVolumes(EditionLanguage.De, 0))));
    }

    /// <summary>
    /// The text is found in every title regardless of case, diacritics, width and the kind of kana, and every word has to be found
    /// </summary>
    /// <param name="text">Search text</param>
    /// <param name="isMatch">Whether the series is expected to match</param>
    [Theory]
    [InlineData("Sousou", true)]
    [InlineData("Beyond Journey", true)]
    [InlineData("葬送", true)]
    [InlineData("FRIEREN", true)]
    [InlineData("sousōu", true)]
    [InlineData("pokemon", true)]
    [InlineData("ふりーれん", true)]
    [InlineData("ＦＲＩＥＲＥＮ", true)]
    [InlineData("frieren beyond", true)]
    [InlineData("  end   frieren ", true)]
    [InlineData("sousou journey", true)]
    [InlineData("frieren naruto", false)]
    [InlineData("naruto", false)]
    public void TextIsFoundInEveryTitle(string text, bool isMatch)
    {
        var entry = CreateEntry(SyncTestData.CreateSeries() with
                                                            {
                                                                TitleRomaji = "Sousou no Frieren Pokémon",
                                                                TitleEnglish = "Frieren: Beyond Journey's End",
                                                                TitleNative = "葬送のフリーレン"
                                                            });

        _filter.Text = text;

        Assert.Equal(isMatch, _filter.Matches(entry));
    }

    /// <summary>
    /// A series without an English and a native title is found by its romanized title only
    /// </summary>
    [Fact]
    public void UnknownTitlesDoNotMatch()
    {
        _filter.Text = "series";

        Assert.True(_filter.Matches(CreateEntry()));

        _filter.Text = "other";

        Assert.False(_filter.Matches(CreateEntry()));
    }

    /// <summary>
    /// Only series of the selected type match
    /// </summary>
    [Fact]
    public void TypeIsCompared()
    {
        var lightNovel = CreateEntry(SyncTestData.CreateSeries() with
                                                                 {
                                                                     Type = SeriesType.LightNovel
                                                                 });

        _filter.Type = SeriesType.LightNovel;

        Assert.True(_filter.Matches(lightNovel));
        Assert.False(_filter.Matches(CreateEntry()));
    }

    /// <summary>
    /// Only series with an edition in the selected language match
    /// </summary>
    [Fact]
    public void LanguageIsCompared()
    {
        _filter.Language = EditionLanguage.En;

        Assert.True(_filter.Matches(CreateEntry(CreateVolumes(EditionLanguage.De, 0), CreateVolumes(EditionLanguage.En, 0))));
        Assert.False(_filter.Matches(CreateEntry(CreateVolumes(EditionLanguage.De, 0))));
        Assert.False(_filter.Matches(CreateEntry()));
    }

    /// <summary>
    /// A volume is missing if it is neither received nor ordered
    /// </summary>
    /// <param name="status">Status of the only volume</param>
    /// <param name="isMatch">Whether the series is expected to match</param>
    [Theory]
    [InlineData(VolumeStatus.NotOwned, true)]
    [InlineData(VolumeStatus.Wishlist, true)]
    [InlineData(VolumeStatus.Ordered, false)]
    [InlineData(VolumeStatus.Received, false)]
    public void MissingVolumesAreFound(VolumeStatus status, bool isMatch)
    {
        var store = new CollectionStore();
        var series = SyncTestData.CreateSeries();
        var edition = SyncTestData.CreateEdition(series);
        var volume = SyncTestData.CreateVolume(edition) with
                                                        {
                                                            Status = status
                                                        };

        store.ApplyChanges(SyncTestData.CreateChanges(1, series, edition, volume), []);

        _filter.HasMissingVolumes = true;

        Assert.Equal(isMatch, _filter.Matches(Assert.Single(SeriesOverview.Create(store))));
    }

    /// <summary>
    /// A series without volumes has no missing volumes
    /// </summary>
    [Fact]
    public void SeriesWithoutVolumesHasNoMissingVolumes()
    {
        _filter.HasMissingVolumes = true;

        Assert.False(_filter.Matches(CreateEntry()));
        Assert.False(_filter.Matches(CreateEntry(CreateVolumes(EditionLanguage.De, 0))));
    }

    /// <summary>
    /// With a selected language, the missing volumes of other languages are irrelevant
    /// </summary>
    [Fact]
    public void MissingVolumesOnlyRegardSelectedLanguage()
    {
        var entry = CreateEntry(CreateVolumes(EditionLanguage.De, 0), CreateVolumes(EditionLanguage.En, 1));

        _filter.HasMissingVolumes = true;

        Assert.True(_filter.Matches(entry));

        _filter.Language = EditionLanguage.En;

        Assert.True(_filter.Matches(entry));

        _filter.Language = EditionLanguage.De;

        Assert.False(_filter.Matches(entry));
    }

    /// <summary>
    /// A series has to meet all criteria
    /// </summary>
    /// <param name="text">Search text</param>
    /// <param name="type">Selected type</param>
    /// <param name="language">Selected language</param>
    /// <param name="hasMissingVolumes">Whether volumes have to be missing</param>
    /// <param name="isMatch">Whether the series is expected to match</param>
    [Theory]
    [InlineData("series", SeriesType.Manga, EditionLanguage.De, false, true)]
    [InlineData("other", SeriesType.Manga, EditionLanguage.De, false, false)]
    [InlineData("series", SeriesType.LightNovel, EditionLanguage.De, false, false)]
    [InlineData("series", SeriesType.Manga, EditionLanguage.En, false, false)]
    [InlineData("series", SeriesType.Manga, EditionLanguage.De, true, false)]
    public void CriteriaAreCombined(string text, SeriesType type, EditionLanguage language, bool hasMissingVolumes, bool isMatch)
    {
        _filter.Text = text;
        _filter.Type = type;
        _filter.Language = language;
        _filter.HasMissingVolumes = hasMissingVolumes;

        Assert.Equal(isMatch, _filter.Matches(CreateEntry(CreateVolumes(EditionLanguage.De, 0))));
    }

    /// <summary>
    /// Creates an entry for the default series
    /// </summary>
    /// <param name="languages">Volumes per language</param>
    /// <returns>The entry</returns>
    private static SeriesOverviewEntry CreateEntry(params SeriesLanguageVolumes[] languages)
    {
        return CreateEntry(SyncTestData.CreateSeries(), languages);
    }

    /// <summary>
    /// Creates an entry
    /// </summary>
    /// <param name="series">Series</param>
    /// <param name="languages">Volumes per language</param>
    /// <returns>The entry</returns>
    private static SeriesOverviewEntry CreateEntry(SeriesDto series, params SeriesLanguageVolumes[] languages)
    {
        return new SeriesOverviewEntry
               {
                   Series = series,
                   Languages = languages
               };
    }

    /// <summary>
    /// Creates the counts of a language with one received volume
    /// </summary>
    /// <param name="language">Language</param>
    /// <param name="missing">Number of missing volumes</param>
    /// <returns>The counts</returns>
    private static SeriesLanguageVolumes CreateVolumes(EditionLanguage language, int missing)
    {
        return new SeriesLanguageVolumes
               {
                   Language = language,
                   Received = 1,
                   Missing = missing,
                   Total = missing + 1
               };
    }

    #endregion // Methods
}