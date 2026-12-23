using AngleSharp.Dom;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the page showing the editions of a series with their volumes
/// </summary>
public sealed class SeriesDetailPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Text shown if the server did not answer
    /// </summary>
    private const string UnconfirmedText = "It is not certain that everything was saved. Try again; nothing will be applied twice.";

    /// <summary>
    /// Text shown if the server rejected a command
    /// </summary>
    private const string IncompleteText = "Not everything could be saved, because the entry was deleted in the meantime.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time after which a deletion can be confirmed
    /// </summary>
    private static readonly TimeSpan _confirmationDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Provides the time, which only passes when a test advances it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new();

    /// <summary>
    /// Server storing the collection
    /// </summary>
    private readonly CollectionServerStub _collection;

    /// <summary>
    /// Series shown by the page
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries(30002);

    /// <summary>
    /// First edition of the series
    /// </summary>
    private readonly EditionDto _first;

    /// <summary>
    /// Second edition of the series
    /// </summary>
    private readonly EditionDto _second;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SeriesDetailPageTests"/> class
    /// </summary>
    public SeriesDetailPageTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        _collection = new CollectionServerStub(Server);
        _first = CreateEdition(_series, "First", 1);
        _second = CreateEdition(_series, "Second", 2);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The header shows the cover, every title once, the type and a link to AniList
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task HeaderShowsSeries()
    {
        var coverId = Guid.CreateVersion7();

        _collection.Store(_series with
                                  {
                                      Type = SeriesType.LightNovel,
                                      TitleRomaji = "Romaji",
                                      TitleEnglish = "Romaji",
                                      TitleNative = "Native",
                                      CoverImageId = coverId
                                  });

        var cut = await RenderPageAsync();

        Assert.Equal("Romaji", cut.Find("h1").TextContent);
        Assert.Equal($"api/covers/{coverId}", cut.Find("img").GetAttribute("src"));
        Assert.Equal(["Native", "Light novel"], cut.FindAll(".media-summary__detail").Select(element => element.TextContent));
        Assert.Equal("https://anilist.co/manga/30002", cut.Find(".media-summary a").GetAttribute("href"));
        Assert.Equal("noopener noreferrer", cut.Find(".media-summary a").GetAttribute("rel"));
        Assert.Contains("This series has no editions yet.", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// A series without a cover has an empty box instead of a broken image
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingCoverHasNoImage()
    {
        _collection.Store(_series);

        var cut = await RenderPageAsync();

        Assert.Empty(cut.FindAll("img"));
        Assert.Single(cut.FindAll(".media-summary__cover"));
    }

    /// <summary>
    /// The page waits for the first pull and then shows the series without a new navigation
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PageWaitsForCollection()
    {
        _collection.Store(_series, _first);

        var cut = Render<SeriesDetailPage>(parameters => parameters.Add(page => page.Id, _series.Id));

        Assert.Single(cut.FindComponents<LoadingIndicator>());
        Assert.Equal("Series", cut.Find("h1").TextContent);

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".edition")));
        Assert.Empty(cut.FindComponents<LoadingIndicator>());
    }

    /// <summary>
    /// A series that does not exist or is deleted is reported
    /// </summary>
    /// <param name="isStored">Whether the server stores the series as deleted</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnknownSeriesIsReported(bool isStored)
    {
        if (isStored)
        {
            _collection.Store(_series with
                                      {
                                          IsDeleted = true
                                      });
        }

        var cut = await RenderPageAsync();

        Assert.Contains("This series is not part of the collection.", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("series", cut.Find("a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("button"));
    }

    /// <summary>
    /// Every edition has its own section with its own volumes in ascending order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditionsHaveOwnVolumeGrids()
    {
        var third = CreateEdition(_series, "Third", 3) with
                                                       {
                                                           Language = EditionLanguage.En,
                                                           Publisher = "Publisher",
                                                           IsSpecialEdition = true
                                                       };

        _collection.Store(_series, _first, _second, third);
        AddVolumes(_first, 10, 2, 1);
        AddVolumes(_second, 5);

        var cut = await RenderPageAsync();

        Assert.Equal(["First", "Second", "Third"], cut.FindAll(".edition h2").Select(element => element.TextContent));
        Assert.Equal(["1", "2", "10"], GetTiles(cut, _first));
        Assert.Equal(["5"], GetTiles(cut, _second));
        Assert.Empty(GetTiles(cut, third));
        Assert.Contains("This edition has no volumes yet.", FindSection(cut, third).TextContent, StringComparison.Ordinal);
        Assert.Equal("German", FindSection(cut, _first).QuerySelector(".edition__detail")?.TextContent);
        Assert.Equal("English · Publisher · Special edition", FindSection(cut, third).QuerySelector(".edition__detail")?.TextContent);
    }

    /// <summary>
    /// One tap changes the status of all selected volumes, across editions and in one request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StatusOfSelectedVolumesIsChangedInOneRequest()
    {
        _collection.Store(_series, _first, _second);

        var volumes = AddVolumes(_first, 1, 2, 3);
        var other = AddVolumes(_second, 1)[0] with
                                              {
                                                  Version = 7,
                                                  Status = VolumeStatus.Received
                                              };

        _collection.Store(other);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Select volumes");

        Assert.True(FindButton(cut, "Received").HasAttribute("disabled"));

        FindTile(cut, _first, "1").Click();
        FindTile(cut, _first, "3").Click();
        FindTile(cut, _second, "1").Click();

        Assert.Equal("3 selected", cut.Find(".selection-bar [role=status]").TextContent);

        ClickButton(cut, "Received");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".selection-bar")));

        // A volume that already has the status is included, because it may have been changed by another user in the meantime.
        Assert.Equal([
                         (volumes[0].Id, 1L, VolumeStatus.Received),
                         (volumes[2].Id, 1L, VolumeStatus.Received),
                         (other.Id, 7L, VolumeStatus.Received)
                     ],
                     Assert.Single(_collection.SentCommands)
                           .Cast<SetVolumeStatusCommand>()
                           .Select(command => (command.EntityId, command.BaseVersion, command.Status)));
        Assert.Contains("volume-tile--received", FindTile(cut, _first, "1").ClassList);
        Assert.Contains("volume-tile--not-owned", FindTile(cut, _first, "2").ClassList);
        Assert.Contains("volume-tile--received", FindTile(cut, _first, "3").ClassList);
        Assert.Empty(cut.FindAll("#series-detail-problem"));
    }

    /// <summary>
    /// All volumes of one edition can be selected at once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AllVolumesOfEditionCanBeSelected()
    {
        _collection.Store(_series, _first, _second);
        AddVolumes(_first, 1, 2);

        var volumes = AddVolumes(_second, 1, 2, 3);
        var cut = await RenderPageAsync();

        ClickButton(cut, "Select volumes");
        FindTile(cut, _second, "2").Click();
        FindButton(FindSection(cut, _second), "Select all").Click();

        Assert.All(FindSection(cut, _second).QuerySelectorAll(".volume-tile"), tile => Assert.Equal("true", tile.GetAttribute("aria-pressed")));
        Assert.All(FindSection(cut, _first).QuerySelectorAll(".volume-tile"), tile => Assert.Equal("false", tile.GetAttribute("aria-pressed")));

        ClickButton(cut, "Wishlist");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".selection-bar")));
        Assert.Equal(volumes.Select(volume => volume.Id), Assert.Single(_collection.SentCommands).Select(command => command.EntityId));
    }

    /// <summary>
    /// Volumes can be deselected, and cancelling the selection changes nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SelectionCanBeCancelled()
    {
        _collection.Store(_series, _first);
        AddVolumes(_first, 1, 2);

        var cut = await RenderPageAsync();

        Assert.Equal(2, cut.FindAll("a.volume-tile").Count);

        ClickButton(cut, "Select volumes");

        Assert.Empty(cut.FindAll("a.volume-tile"));

        FindTile(cut, _first, "1").Click();
        FindTile(cut, _first, "2").Click();
        FindTile(cut, _first, "1").Click();

        Assert.Equal("false", FindTile(cut, _first, "1").GetAttribute("aria-pressed"));
        Assert.Equal("1 selected", cut.Find(".selection-bar [role=status]").TextContent);

        ClickButton(cut, "Cancel");

        Assert.Equal(2, cut.FindAll("a.volume-tile").Count);
        Assert.Empty(_collection.SentCommands);

        ClickButton(cut, "Select volumes");

        Assert.Equal("0 selected", cut.Find(".selection-bar [role=status]").TextContent);
    }

    /// <summary>
    /// A selected volume another user deletes is no longer selected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeDeletedInMeantimeIsNotSelected()
    {
        _collection.Store(_series, _first);

        var volumes = AddVolumes(_first, 1, 2);
        var cut = await RenderPageAsync();

        ClickButton(cut, "Select volumes");
        FindTile(cut, _first, "1").Click();
        FindTile(cut, _first, "2").Click();

        _collection.Store(volumes[0] with
                                     {
                                         IsDeleted = true
                                     });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("1 selected", cut.Find(".selection-bar [role=status]").TextContent));

        ClickButton(cut, "Ordered");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".selection-bar")));
        Assert.Equal(volumes[1].Id, Assert.Single(Assert.Single(_collection.SentCommands)).EntityId);
    }

    /// <summary>
    /// The next volume follows the highest number, regardless of gaps, and is added with one tap
    /// </summary>
    /// <param name="highest">Highest number of the edition, or <see langword="null"/> if it has no volumes</param>
    /// <param name="expected">Expected number</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null, 1)]
    [InlineData(2.0, 3)]
    [InlineData(2.5, 3)]
    public async Task NextVolumeIsAdded(double? highest, int expected)
    {
        _collection.Store(_series, _first);

        if (highest != null)
        {
            AddVolumes(_first, 0, (decimal)highest.Value);
        }

        var cut = await RenderPageAsync();

        ClickButton(cut, $"Add volume {expected}");

        cut.WaitForAssertion(() => Assert.False(cut.Find("fieldset").HasAttribute("disabled")));

        var command = Assert.IsType<CreateVolumeCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((_first.Id, expected), (command.EditionId, command.Number));
        Assert.Equal($"{expected}", GetTiles(cut, _first)[^1]);
        FindButton(cut, $"Add volume {expected + 1}");
    }

    /// <summary>
    /// A range of volumes is added in one request without the ones that already exist
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingVolumesOfRangeAreAdded()
    {
        _collection.Store(_series, _first, _second);
        AddVolumes(_first, 1.0m, 3);
        AddVolumes(_second, 2);

        var cut = await RenderPageAsync();

        FindButton(FindSection(cut, _first), "Add several volumes").Click();

        Assert.Equal("4", cut.Find("#add-volumes-from").GetAttribute("value"));
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() is "Select volumes" or "Add several volumes");

        cut.Find("#add-volumes-from").Change("1");
        cut.Find("#add-volumes-to").Change("4");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));

        var commands = Assert.Single(_collection.SentCommands).Cast<CreateVolumeCommand>().ToList();

        Assert.Equal([2m, 4m], commands.Select(command => command.Number));
        Assert.All(commands, command => Assert.Equal(_first.Id, command.EditionId));
        Assert.Equal(["1", "2", "3", "4"], GetTiles(cut, _first));
        Assert.Equal(["2"], GetTiles(cut, _second));
    }

    /// <summary>
    /// A range that cannot be added is explained, and nothing is sent
    /// </summary>
    /// <param name="from">First number</param>
    /// <param name="to">Last number</param>
    /// <param name="isExisting">Whether the text is expected that all volumes already exist</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("3", "", false)]
    [InlineData("", "3", false)]
    [InlineData("3", "x", false)]
    [InlineData("3", "4.5", false)]
    [InlineData("-1", "3", false)]
    [InlineData("4", "3", false)]
    [InlineData("1", "501", false)]
    [InlineData("0", "2147483647", false)]
    [InlineData("1", "2", true)]
    public async Task InvalidRangeIsNotSent(string from, string to, bool isExisting)
    {
        _collection.Store(_series, _first);
        AddVolumes(_first, 1, 2);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add several volumes");
        cut.Find("#add-volumes-from").Change(from);
        cut.Find("#add-volumes-to").Change(to);

        Assert.Empty(cut.FindAll("[role=alert]"));

        cut.Find("form").Submit();

        Assert.Equal(isExisting
                         ? "All of these volumes already exist."
                         : "Enter whole numbers in ascending order, at most 500 volumes at once.",
                     cut.Find("form [role=alert]").TextContent);
        Assert.Empty(_collection.SentCommands);

        ClickButton(cut, "Cancel");

        Assert.Empty(cut.FindAll("form"));
    }

    /// <summary>
    /// If the server does not answer, only the same commands can be sent again, so no volume is created twice
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredCommandsAreRepeated()
    {
        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        _collection.LoseAnswers();
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        ClickButton(cut, "Add several volumes");
        cut.Find("#add-volumes-to").Change("2");
        cut.Find("form").Submit();

        AssertProblem(cut, UnconfirmedText);
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Empty(GetTiles(cut, _first));

        // The disabled controls do not send other commands either.
        cut.Find("form").Submit();
        Assert.Single(_collection.SentCommands);

        _collection.StubCommands(_ => null);
        _collection.StubChanges();

        Assert.Null(FindButton(cut, "Try again").Closest("fieldset"));
        ClickButton(cut, "Try again");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));
        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.Equal(["1", "2"], GetTiles(cut, _first));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("#series-detail-problem"));
    }

    /// <summary>
    /// A second tap while a request is running sends nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RunningRequestBlocksFurtherCommands()
    {
        var answer = new TaskCompletionSource();

        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                await answer.Task;

                                return _collection.CreateResponse(_collection.SentCommands[^1], _ => null);
                            });

        var firstClick = FindButton(cut, "Add volume 1").ClickAsync();

        cut.WaitForAssertion(() => Assert.True(cut.Find("fieldset").HasAttribute("disabled")));

        // The volume is already visible, so the button offers the next one.
        var secondClick = FindButton(cut, "Add volume 2").ClickAsync();

        // A second request would wait for the first one, so both clicks are awaited after the answer.
        answer.SetResult();

        await firstClick;
        await secondClick;

        Assert.Single(_collection.SentCommands);
        Assert.Equal(["1"], GetTiles(cut, _first));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// Rejected commands are reported, and the page shows what the server stores
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedCommandsAreReported()
    {
        _collection.Store(_series, _first);

        var volumes = AddVolumes(_first, 1, 2);
        var cut = await RenderPageAsync();

        _collection.StubCommands(command => command.EntityId == volumes[0].Id
                                                ? SyncCommandError.Deleted
                                                : null);

        ClickButton(cut, "Select volumes");
        FindButton(cut, "Select all").Click();
        ClickButton(cut, "Received");

        AssertProblem(cut, IncompleteText);
        Assert.Contains("volume-tile--not-owned", FindTile(cut, _first, "1").ClassList);
        Assert.Contains("volume-tile--received", FindTile(cut, _first, "2").ClassList);
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() == "Try again");

        ClickButton(cut, "Select volumes");

        Assert.Empty(cut.FindAll("#series-detail-problem"));
    }

    /// <summary>
    /// A new edition is created with its volumes in one request and has a section of its own
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditionIsAddedWithVolumes()
    {
        _collection.Store(_series, _first);
        AddVolumes(_first, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add edition");

        Assert.True(string.IsNullOrEmpty(cut.Find("#edition-form-name").GetAttribute("value")));
        Assert.True(string.IsNullOrEmpty(cut.Find("#edition-form-volume-count").GetAttribute("value")));
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() is "Add edition" or "Edit edition" or "Select volumes");

        cut.Find("#edition-form-name").Change(" New ");
        cut.Find("#edition-form-language").Change("De");
        cut.Find("#edition-form-publisher").Change("Publisher");
        cut.Find("#edition-form-special-edition").Change(true);
        cut.Find("#edition-form-volume-count").Change("3");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));

        var commands = Assert.Single(_collection.SentCommands);
        var edition = Assert.IsType<CreateEditionCommand>(commands[0]);

        Assert.Equal((_series.Id, "New", EditionLanguage.De, "Publisher", true),
                     (edition.SeriesId, edition.Name, edition.Language, edition.Publisher, edition.IsSpecialEdition));
        Assert.Equal([(edition.EntityId, 1m), (edition.EntityId, 2m), (edition.EntityId, 3m)],
                     commands.Skip(1)
                             .Cast<CreateVolumeCommand>()
                             .Select(command => (command.EditionId, command.Number)));
        Assert.Equal(["1", "2", "3"], cut.FindAll($"#edition-{edition.EntityId} .volume-tile__text").Select(element => element.TextContent));
        Assert.Equal(["1"], GetTiles(cut, _first));
    }

    /// <summary>
    /// The values of an edition can be changed, but not its volumes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditionIsEdited()
    {
        _collection.Store(_series,
                          _first with
                                 {
                                     Version = 3,
                                     Publisher = "Publisher",
                                     IsSpecialEdition = true
                                 },
                          _second);
        AddVolumes(_first, 1, 2);

        var cut = await RenderPageAsync();

        FindButton(FindSection(cut, _first), "Edit edition").Click();

        Assert.NotNull(cut.Find("form").Closest($"#edition-{_first.Id}"));
        Assert.Equal("First", cut.Find("#edition-form-name").GetAttribute("value"));
        Assert.Equal("De", cut.Find("#edition-form-language").GetAttribute("value"));
        Assert.Equal("Publisher", cut.Find("#edition-form-publisher").GetAttribute("value"));
        Assert.True(cut.Find("#edition-form-special-edition").HasAttribute("checked"));
        Assert.Empty(cut.FindAll("#edition-form-volume-count"));

        cut.Find("#edition-form-name").Change(" Changed ");
        cut.Find("#edition-form-language").Change("En");
        cut.Find("#edition-form-publisher").Change("  ");
        cut.Find("#edition-form-special-edition").Change(false);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));

        var command = Assert.IsType<UpdateEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((_first.Id, 3L, "Changed", EditionLanguage.En, null, false),
                     (command.EntityId, command.BaseVersion, command.Name, command.Language, command.Publisher, command.IsSpecialEdition));
        Assert.Equal("Changed", FindSection(cut, _first).QuerySelector("h2")?.TextContent);
        Assert.Equal("English", FindSection(cut, _first).QuerySelector(".edition__detail")?.TextContent);
        Assert.Equal(["1", "2"], GetTiles(cut, _first));
        Assert.Equal("Second", FindSection(cut, _second).QuerySelector("h2")?.TextContent);
    }

    /// <summary>
    /// If another user changes the edition while its form is open, the entered values stay and the update is based on the version the
    /// user has seen, so that the server recognizes the conflict
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditIsBasedOnVersionShown()
    {
        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit edition");
        cut.Find("#edition-form-publisher").Change("Entered");

        _collection.Store(_first with
                                 {
                                     Version = 2,
                                     Name = "Other user"
                                 });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("Other user", FindSection(cut, _first).QuerySelector("h2")?.TextContent));
        Assert.Equal("First", cut.Find("#edition-form-name").GetAttribute("value"));
        Assert.Equal("Entered", cut.Find("#edition-form-publisher").GetAttribute("value"));

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));

        var command = Assert.IsType<UpdateEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((1L, "First", "Entered"), (command.BaseVersion, command.Name, command.Publisher));
    }

    /// <summary>
    /// Invalid values are reported at their field, and nothing is sent
    /// </summary>
    /// <param name="name">Name of the edition</param>
    /// <param name="publisherLength">Length of the publisher</param>
    /// <param name="volumeCount">Number of volumes</param>
    /// <param name="expected">Expected error</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("  ", 0, "1", "Enter a name with at most 200 characters.")]
    [InlineData("Edition", 201, "1", "Enter a publisher with at most 200 characters.")]
    [InlineData("Edition", 0, "501", "Enter a number between 0 and 500.")]
    public async Task InvalidEditionIsNotSent(string name, int publisherLength, string volumeCount, string expected)
    {
        _collection.Store(_series);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add edition");
        cut.Find("#edition-form-name").Change(name);
        cut.Find("#edition-form-publisher").Change(new string('a', publisherLength));
        cut.Find("#edition-form-volume-count").Change(volumeCount);

        Assert.Empty(cut.FindAll("[role=alert]"));

        cut.Find("form").Submit();

        Assert.Equal(expected, cut.Find(".form__field [role=alert]").TextContent);
        Assert.Single(cut.FindAll("[role=alert]"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A value the server cannot store is reported without sending anything, and the form stays open
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task InvalidCommandsAreNotSent()
    {
        _collection.Store(_series);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add edition");
        cut.Find("#edition-form-name").Change("a\0b");
        cut.Find("form").Submit();

        AssertProblem(cut, "The change could not be saved.");
        Assert.Empty(_collection.SentCommands);
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Single(cut.FindAll("form"));

        ClickButton(cut, "Cancel");

        Assert.Empty(cut.FindAll("form"));
        Assert.Empty(cut.FindAll("#series-detail-problem"));
    }

    /// <summary>
    /// An edition is deleted with its volumes, but only after the user has confirmed it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditionIsDeletedAfterConfirmation()
    {
        _collection.Store(_series, _first, _second);
        AddVolumes(_first, 1, 2);
        AddVolumes(_second, 1);

        var cut = await RenderPageAsync();

        FindButton(FindSection(cut, _first), "Delete edition").Click();

        Assert.Contains("Delete the edition \"First\" with all its volumes (2)? This cannot be undone.", FindSection(cut, _first).TextContent, StringComparison.Ordinal);

        ClickButton(cut, "Cancel");

        Assert.DoesNotContain("This cannot be undone.", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(_collection.SentCommands);

        FindButton(FindSection(cut, _first), "Delete edition").Click();

        Assert.Empty(_collection.SentCommands);

        WaitForConfirmation(cut);
        FindButton(FindSection(cut, _first), "Delete edition").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Second"], cut.FindAll(".edition h2").Select(element => element.TextContent)));

        var command = Assert.IsType<DeleteEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((_first.Id, 1L), (command.EntityId, command.BaseVersion));
        Assert.Equal(["1"], GetTiles(cut, _second));
        Assert.Empty(Services.GetRequiredService<CollectionStore>().GetVolumes(_first.Id));
        FindButton(cut, "Add edition");
    }

    /// <summary>
    /// The button that confirms the deletion can appear under the finger that opened the confirmation, so a double tap must not delete
    /// the edition
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotDeleteEdition()
    {
        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete edition");
        ClickButton(cut, "Delete edition");

        Assert.Empty(_collection.SentCommands);
        Assert.True(FindButton(cut, "Delete edition").HasAttribute("disabled"));
        Assert.False(FindButton(cut, "Cancel").HasAttribute("disabled"));

        _timeProvider.Advance(_confirmationDelay - TimeSpan.FromMilliseconds(1));

        ClickButton(cut, "Delete edition");

        Assert.Empty(_collection.SentCommands);

        // The delay starts anew each time the confirmation is opened.
        ClickButton(cut, "Cancel");
        ClickButton(cut, "Delete edition");

        _timeProvider.Advance(TimeSpan.FromMilliseconds(1));

        Assert.True(FindButton(cut, "Delete edition").HasAttribute("disabled"));

        WaitForConfirmation(cut);
        ClickButton(cut, "Delete edition");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".edition")));
        Assert.IsType<DeleteEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
    }

    /// <summary>
    /// Changing an edition another user has deleted is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditionDeletedInMeantimeIsReported()
    {
        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit edition");
        cut.Find("#edition-form-name").Change("Changed");

        _collection.Store(_first with
                                 {
                                     IsDeleted = true
                                 });
        _collection.StubCommands(_ => SyncCommandError.Deleted);

        cut.Find("form").Submit();

        AssertProblem(cut, IncompleteText);
        Assert.Empty(cut.FindAll(".edition"));
        Assert.Contains("This series has no editions yet.", cut.Markup, StringComparison.Ordinal);
        FindButton(cut, "Add edition");
    }

    /// <summary>
    /// If another user deletes the edition whose form is open, the other actions are available again
    /// </summary>
    /// <param name="button">Button that opens the form</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("Add several volumes")]
    [InlineData("Edit edition")]
    [InlineData("Delete edition")]
    public async Task FormOfDeletedEditionIsClosed(string button)
    {
        _collection.Store(_series, _first, _second);
        AddVolumes(_second, 1);

        var cut = await RenderPageAsync();

        FindButton(FindSection(cut, _first), button).Click();

        Assert.Empty(FindSection(cut, _second).QuerySelectorAll("button"));

        _collection.Store(_first with
                                 {
                                     IsDeleted = true
                                 });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".edition")));
        Assert.Empty(cut.FindAll("form"));
        FindButton(cut, "Select volumes");
        FindButton(FindSection(cut, _second), button);
    }

    /// <summary>
    /// Showing another series ends the selection
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherSeriesResetsPage()
    {
        var other = AddOtherSeries();

        _collection.Store(_series, _first);
        AddVolumes(_first, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Select volumes");
        FindTile(cut, _first, "1").Click();

        ShowSeries(cut, other);

        Assert.Equal("Other", cut.Find("h1").TextContent);
        Assert.Empty(cut.FindAll(".selection-bar"));

        ShowSeries(cut, _series);

        Assert.Empty(cut.FindAll(".selection-bar"));
    }

    /// <summary>
    /// The outcome of a request does not change the page if another series is shown by now
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OutcomeForOtherSeriesIsIgnored()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var other = AddOtherSeries();

        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        Server.RespondAsync(HttpMethod.Post, CollectionServerStub.CommandsPath, _ => answer.Task);

        var click = FindButton(cut, "Add volume 1").ClickAsync();

        cut.WaitForAssertion(() => Assert.Single(_collection.SentCommands));

        ShowSeries(cut, other);

        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));

        ClickButton(cut, "Add several volumes");

        answer.SetException(new HttpRequestException("The answer is lost."));

        await click;

        Assert.Empty(cut.FindAll("#series-detail-problem"));
        Assert.Single(cut.FindAll("form"));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// Creates an edition whose position among the editions is fixed
    /// </summary>
    /// <param name="series">Series the edition belongs to</param>
    /// <param name="name">Name of the edition</param>
    /// <param name="position">Position among the editions</param>
    /// <returns>The edition</returns>
    private static EditionDto CreateEdition(SeriesDto series, string name, int position)
    {
        return SyncTestData.CreateEdition(series) with
                                                  {
                                                      Id = Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(position)),
                                                      Name = name
                                                  };
    }

    /// <summary>
    /// Shows another series without leaving the page
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="series">Series</param>
    private static void ShowSeries(IRenderedComponent<SeriesDetailPage> cut, SeriesDto series)
    {
        cut.Render(parameters => parameters.Add(page => page.Id, series.Id));
    }

    /// <summary>
    /// Finds the section of an edition
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="edition">Edition</param>
    /// <returns>The section</returns>
    private static IElement FindSection(IRenderedComponent<SeriesDetailPage> cut, EditionDto edition)
    {
        return cut.Find($"#edition-{edition.Id}");
    }

    /// <summary>
    /// Gets the texts of the tiles of an edition
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="edition">Edition</param>
    /// <returns>The texts in the order of the tiles</returns>
    private static IReadOnlyList<string> GetTiles(IRenderedComponent<SeriesDetailPage> cut, EditionDto edition)
    {
        return FindSection(cut, edition).QuerySelectorAll(".volume-tile__text")
                                        .Select(element => element.TextContent)
                                        .ToList();
    }

    /// <summary>
    /// Finds the tile of a volume
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="edition">Edition of the volume</param>
    /// <param name="text">Text of the tile</param>
    /// <returns>The tile</returns>
    private static IElement FindTile(IRenderedComponent<SeriesDetailPage> cut, EditionDto edition, string text)
    {
        return FindSection(cut, edition).QuerySelectorAll(".volume-tile")
                                        .Single(tile => tile.QuerySelector(".volume-tile__text")?.TextContent == text);
    }

    /// <summary>
    /// Finds the only button of the page with a text
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="text">Text</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IRenderedComponent<SeriesDetailPage> cut, string text)
    {
        return cut.FindAll("button").Single(button => button.TextContent.Trim() == text);
    }

    /// <summary>
    /// Finds the only button of a section with a text
    /// </summary>
    /// <param name="section">Section</param>
    /// <param name="text">Text</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IElement section, string text)
    {
        return section.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == text);
    }

    /// <summary>
    /// Clicks the only button of the page with a text
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="text">Text</param>
    private static void ClickButton(IRenderedComponent<SeriesDetailPage> cut, string text)
    {
        FindButton(cut, text).Click();
    }

    /// <summary>
    /// Asserts the text describing why the last change did not succeed
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="expected">Expected text</param>
    private static void AssertProblem(IRenderedComponent<SeriesDetailPage> cut, string expected)
    {
        cut.WaitForAssertion(() => Assert.Equal(expected, cut.Find("#series-detail-problem").TextContent));
    }

    /// <summary>
    /// Lets the time pass after which the deletion of an edition can be confirmed
    /// </summary>
    /// <param name="cut">Rendered page showing the confirmation</param>
    private void WaitForConfirmation(IRenderedComponent<SeriesDetailPage> cut)
    {
        _timeProvider.Advance(_confirmationDelay);

        cut.WaitForAssertion(() => Assert.False(FindButton(cut, "Delete edition").HasAttribute("disabled")));
    }

    /// <summary>
    /// Adds volumes to an edition on the server
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <param name="numbers">Numbers of the volumes</param>
    /// <returns>The volumes in the order of the numbers</returns>
    private IReadOnlyList<VolumeDto> AddVolumes(EditionDto edition, params decimal[] numbers)
    {
        var volumes = numbers.Select(number => SyncTestData.CreateVolume(edition, number)).ToList();

        _collection.Store([.. volumes]);

        return volumes;
    }

    /// <summary>
    /// Adds another series with an edition to the server
    /// </summary>
    /// <returns>The series</returns>
    private SeriesDto AddOtherSeries()
    {
        var series = SyncTestData.CreateSeries(2) with
                                                  {
                                                      TitleRomaji = "Other"
                                                  };

        _collection.Store(series, CreateEdition(series, "Edition", 1));

        return series;
    }

    /// <summary>
    /// Loads the changes of the server
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task PullAsync()
    {
        Assert.True(await Services.GetRequiredService<SyncService>().PullAsync());
    }

    /// <summary>
    /// Loads the collection and opens the page of the series
    /// </summary>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<SeriesDetailPage>> RenderPageAsync()
    {
        await PullAsync();

        return Render<SeriesDetailPage>(parameters => parameters.Add(page => page.Id, _series.Id));
    }

    #endregion // Methods
}