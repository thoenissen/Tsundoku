using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests which series, edition and volume are proposed for the result of a lookup
/// </summary>
public sealed class VolumeProposalsTests
{
    #region Constants

    /// <summary>
    /// ISBN of a German book
    /// </summary>
    private const string GermanIsbn = "9783551756367";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Store holding the collection
    /// </summary>
    private readonly CollectionStore _store = new();

    /// <summary>
    /// Entities of the collection
    /// </summary>
    private readonly List<SyncEntityDto> _entities = [];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// A volume the DNB knows is found in the German edition of its publisher, although its names differ in case and punctuation
    /// </summary>
    [Fact]
    public void VolumeOfDnbIsPreselected()
    {
        var series = AddSeries("ONE PIECE");
        var german = AddEdition(series, EditionLanguage.De, "Carlsen");

        AddEdition(series, EditionLanguage.En, "VIZ Media");

        var volume = AddVolume(german, 26);

        AddVolume(german, 27);

        var metadata = CreateMetadata("One piece", "Carlsen Manga!");

        Assert.Equal(german, FindEdition(metadata));
        Assert.Equal(new VolumeProposal
                     {
                         VolumeId = volume.Id
                     },
                     VolumeProposals.FindVolume(_store, german.Id, 26));
    }

    /// <summary>
    /// The title of the volume is used if the title of the series is unknown, and every title of the series counts
    /// </summary>
    /// <param name="title">Title found by the lookup</param>
    [Theory]
    [InlineData("Kimetsu no Yaiba")]
    [InlineData("demon slayer")]
    [InlineData("鬼滅の刃")]
    public void EveryTitleOfSeriesCounts(string title)
    {
        var edition = AddEdition(AddSeries("Kimetsu no Yaiba", "Demon Slayer", "鬼滅の刃"));

        Assert.Equal(edition,
                     FindEdition(CreateMetadata(null) with
                                                      {
                                                          Title = title
                                                      }));
    }

    /// <summary>
    /// Case, diacritics, width and punctuation make no difference
    /// </summary>
    /// <param name="title">Title found by the lookup</param>
    /// <param name="recordedTitle">Title of the series</param>
    [Theory]
    [InlineData("Re:Zero", "RE ZERO")]
    [InlineData("Pokemon", "Pokémon")]
    [InlineData("Pokemon", "Poke\u0301mon")]
    [InlineData("ＯＮＥ", "one")]
    [InlineData("One-Punch Man!", "One Punch Man")]
    public void UnimportantDifferencesAreIgnored(string title, string recordedTitle)
    {
        var edition = AddEdition(AddSeries(recordedTitle));

        Assert.Equal(edition, FindEdition(CreateMetadata(title)));
    }

    /// <summary>
    /// A manga and the light novel with the same title are both listed first, but none is preselected
    /// </summary>
    [Fact]
    public void EqualTitlesAreNotPreselected()
    {
        AddEdition(AddSeries("Overlord Gaiden"));

        var manga = AddEdition(AddSeries("Overlord"));
        var novel = AddEdition(AddSeries("Overlord"));
        var metadata = CreateMetadata("Overlord");

        Assert.Null(FindEdition(metadata));
        Assert.Equal(new[] { manga.Id, novel.Id }.Order(), FindCandidates(metadata).Take(2).Order());
        Assert.Equal(3, FindCandidates(metadata).Count);
    }

    /// <summary>
    /// A title that is only contained in another one is listed but not preselected, because it can be the one of a spin-off
    /// </summary>
    [Fact]
    public void ContainedTitleIsOnlyListed()
    {
        var spinOff = AddEdition(AddSeries("Boruto: Naruto Next Generations"));
        var metadata = CreateMetadata("Naruto");

        Assert.Null(FindEdition(metadata));
        Assert.Equal([spinOff.Id], FindCandidates(metadata));

        var original = AddEdition(AddSeries("NARUTO"));

        Assert.Equal(original, FindEdition(metadata));
        Assert.Equal([original.Id, spinOff.Id], FindCandidates(metadata));
    }

    /// <summary>
    /// A German title that shares words with the recorded one is listed but not preselected. The series with the most shared words comes
    /// first, then the one with the first title.
    /// </summary>
    [Fact]
    public void SimilarTitlesAreOrderedBySharedWords()
    {
        const string germanTitle = "Frieren - nach dem Ende der Reise";

        var ending = AddEdition(AddSeries("Reise zum Mond"));
        var frieren = AddEdition(AddSeries("Sousou no Frieren", "Frieren: Beyond Journey's Ende"));
        var world = AddEdition(AddSeries("Ende einer Welt"));

        AddEdition(AddSeries("Berserk"));
        AddEdition(AddSeries("Der Mond"));

        var metadata = CreateMetadata(germanTitle);

        Assert.Null(FindEdition(metadata));
        Assert.Equal([frieren.Id, world.Id, ending.Id], FindCandidates(metadata));
    }

    /// <summary>
    /// The group of the ISBN decides about the language, and a group of another language fits no edition
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="expected">Language of the preselected edition</param>
    [Theory]
    [InlineData("9783551756367", EditionLanguage.De)]
    [InlineData("9781974700523", EditionLanguage.En)]
    [InlineData("9780316073875", EditionLanguage.En)]
    [InlineData("9798400900013", EditionLanguage.En)]
    [InlineData("9782811645489", null)]
    [InlineData("9791032700013", null)]
    public void IsbnGroupDecidesAboutLanguage(string isbn, EditionLanguage? expected)
    {
        var series = AddSeries("One Piece");

        AddEdition(series, EditionLanguage.De);
        AddEdition(series, EditionLanguage.En);

        Load();

        Assert.Equal(expected, VolumeProposals.FindEdition(_store, isbn, CreateMetadata("One Piece"))?.Language);
    }

    /// <summary>
    /// The edition of the publisher is preferred to one without a publisher, and a regular edition to a special one
    /// </summary>
    [Fact]
    public void PublisherAndKindOfEditionDecide()
    {
        var series = AddSeries("One Piece");

        AddEdition(series, EditionLanguage.De, "Panini");
        AddEdition(series);

        var regular = AddEdition(series, EditionLanguage.De, "Carlsen");

        AddEdition(series, EditionLanguage.De, "Carlsen", true);

        Assert.Equal(regular, FindEdition(CreateMetadata("One Piece", "Carlsen Manga!")));
    }

    /// <summary>
    /// A single edition of another publisher is not preselected, because it can belong to the manga while the novel was scanned. An
    /// unknown publisher on one of the sides is no contradiction.
    /// </summary>
    /// <param name="publisher">Publisher found by the lookup</param>
    /// <param name="recordedPublisher">Publisher of the edition</param>
    /// <param name="isExpected">Whether the edition is preselected</param>
    [Theory]
    [InlineData("Tokyopop", "Carlsen", false)]
    [InlineData("Tokyopop", "Tokyopop GmbH", true)]
    [InlineData("Tokyopop", null, true)]
    [InlineData(null, "Carlsen", true)]
    public void EditionOfOtherPublisherIsNotPreselected(string? publisher, string? recordedPublisher, bool isExpected)
    {
        var edition = AddEdition(AddSeries("One Piece"), EditionLanguage.De, recordedPublisher);
        var metadata = CreateMetadata("One Piece", publisher);

        Assert.Equal(isExpected ? edition : null, FindEdition(metadata));
        Assert.Equal([edition.Id], FindCandidates(metadata));
    }

    /// <summary>
    /// If two editions fit equally well, none is preselected
    /// </summary>
    [Fact]
    public void TwoFittingEditionsAreNotPreselected()
    {
        var series = AddSeries("One Piece");

        AddEdition(series, EditionLanguage.De, "Carlsen");
        AddEdition(series, EditionLanguage.De, "Carlsen");

        Assert.Null(FindEdition(CreateMetadata("One Piece", "Carlsen")));
    }

    /// <summary>
    /// Only a volume that is clearly the looked-up one is proposed, and a new one only if the number is not recorded
    /// </summary>
    [Fact]
    public void OnlyUnambiguousVolumeIsProposed()
    {
        var edition = AddEdition(AddSeries("One Piece"));

        AddVolume(edition, 1, SyncTestData.Isbn);
        AddVolume(edition, 2);
        AddVolume(edition, 2);

        Load();

        Assert.Equal(new VolumeProposal(), VolumeProposals.FindVolume(_store, edition.Id, null));
        Assert.Equal(new VolumeProposal
                     {
                         HasOtherIsbn = true
                     },
                     VolumeProposals.FindVolume(_store, edition.Id, 1));
        Assert.Equal(new VolumeProposal(), VolumeProposals.FindVolume(_store, edition.Id, 2));
        Assert.Equal(new VolumeProposal
                     {
                         IsNewVolume = true
                     },
                     VolumeProposals.FindVolume(_store, edition.Id, 2.5m));
    }

    /// <summary>
    /// The search finds the editions of every series whose titles contain the words
    /// </summary>
    [Fact]
    public void SearchFindsEditions()
    {
        var series = AddSeries("Sousou no Frieren", "Frieren: Beyond Journey's End");
        var german = AddEdition(series);
        var english = AddEdition(series, EditionLanguage.En);

        AddEdition(AddSeries("One Piece"));

        Load();

        Assert.Equal(new[] { german.Id, english.Id }.Order(), VolumeProposals.Search(_store, "journey").Select(candidate => candidate.Edition.Id));
        Assert.Empty(VolumeProposals.Search(_store, "naruto"));
    }

    /// <summary>
    /// Creates the result of a lookup
    /// </summary>
    /// <param name="seriesTitle">Title of the series</param>
    /// <param name="publisher">Publisher</param>
    /// <returns>The result</returns>
    private static IsbnMetadataResponse CreateMetadata(string? seriesTitle, string? publisher = null)
    {
        return new IsbnMetadataResponse
               {
                   Isbn = GermanIsbn,
                   Source = MetadataSource.Dnb,
                   Title = "Title of the volume",
                   SeriesTitle = seriesTitle,
                   Publisher = publisher,
                   FallbackCoverImageUrl = null
               };
    }

    /// <summary>
    /// Adds a series
    /// </summary>
    /// <param name="romaji">Romaji title</param>
    /// <param name="english">English title</param>
    /// <param name="native">Native title</param>
    /// <returns>The series</returns>
    private SeriesDto AddSeries(string romaji, string? english = null, string? native = null)
    {
        var series = SyncTestData.CreateSeries(_entities.Count + 1) with
                                                                    {
                                                                        TitleRomaji = romaji,
                                                                        TitleEnglish = english,
                                                                        TitleNative = native
                                                                    };

        _entities.Add(series);

        return series;
    }

    /// <summary>
    /// Adds an edition
    /// </summary>
    /// <param name="series">Series</param>
    /// <param name="language">Language</param>
    /// <param name="publisher">Publisher</param>
    /// <param name="isSpecialEdition">Whether it is a special edition</param>
    /// <returns>The edition</returns>
    private EditionDto AddEdition(SeriesDto series, EditionLanguage language = EditionLanguage.De, string? publisher = null, bool isSpecialEdition = false)
    {
        var edition = SyncTestData.CreateEdition(series) with
                                                         {
                                                             Language = language,
                                                             Publisher = publisher,
                                                             IsSpecialEdition = isSpecialEdition
                                                         };

        _entities.Add(edition);

        return edition;
    }

    /// <summary>
    /// Adds a volume
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <param name="number">Number</param>
    /// <param name="isbn">ISBN</param>
    /// <returns>The volume</returns>
    private VolumeDto AddVolume(EditionDto edition, decimal number, string? isbn = null)
    {
        var volume = SyncTestData.CreateVolume(edition, number, isbn);

        _entities.Add(volume);

        return volume;
    }

    /// <summary>
    /// Loads the added entities into the store
    /// </summary>
    private void Load()
    {
        _store.ApplyChanges(SyncTestData.CreateChanges(1, [.. _entities]), []);
    }

    /// <summary>
    /// Finds the edition preselected for a German ISBN
    /// </summary>
    /// <param name="metadata">Result of the lookup</param>
    /// <returns>The edition, or <see langword="null"/> if none is preselected</returns>
    private EditionDto? FindEdition(IsbnMetadataResponse metadata)
    {
        Load();

        return VolumeProposals.FindEdition(_store, GermanIsbn, metadata);
    }

    /// <summary>
    /// Gets the identifiers of the listed editions
    /// </summary>
    /// <param name="metadata">Result of the lookup</param>
    /// <returns>The identifiers in their order</returns>
    private IReadOnlyList<Guid> FindCandidates(IsbnMetadataResponse metadata)
    {
        Load();

        return VolumeProposals.FindCandidates(_store, metadata)
                              .Select(candidate => candidate.Edition.Id)
                              .ToList();
    }

    #endregion // Methods
}