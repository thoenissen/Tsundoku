using System.Net;
using System.Net.Http.Json;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Covers;
using Tsundoku.Shared.Features.Progress;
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
    /// Text shown if the server rejected a command
    /// </summary>
    private const string IncompleteText = "Not everything could be saved, because the entry was deleted in the meantime.";

    /// <summary>
    /// Text shown if a change was refused
    /// </summary>
    private const string NotSavedText = "The change could not be saved.";

    /// <summary>
    /// Text shown if a file cannot be used as cover
    /// </summary>
    private const string CoverRefusedText = "This file cannot be used as cover. Choose a JPEG, PNG or WebP image of at most 5 MB.";

    /// <summary>
    /// Text shown if AniList has no cover for the series
    /// </summary>
    private const string CoverUnavailableText = "AniList does not provide a usable cover for this series at the moment.";

    /// <summary>
    /// Text shown if the cover could not be loaded from AniList
    /// </summary>
    private const string CoverNotLoadedText = "The cover could not be loaded from AniList. Please try again in a moment.";

    /// <summary>
    /// Text of the button that takes the cover from AniList
    /// </summary>
    private const string UseAniListCoverText = "Use cover from AniList";

    /// <summary>
    /// Start of the path of an uploaded cover
    /// </summary>
    private const string CoversPath = "/api/covers/";

    /// <summary>
    /// Path of the medium the series is linked to
    /// </summary>
    private const string MediaPath = "/api/anilist/media/30002";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time for which commands are locked after the controls have been replaced
    /// </summary>
    private static readonly TimeSpan _lockDuration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Time after which a test fails if an expected request was not sent
    /// </summary>
    private static readonly TimeSpan _requestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Start of a JPEG file, which is no valid UTF-8
    /// </summary>
    private static readonly byte[] _image = [0xFF, 0xD8, 0x80, 0x00, 0x41];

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

        Server.Respond(HttpMethod.Get, MediaPath, HttpStatusCode.OK, AddSeriesTestData.CreateMedia());
        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.Created));
        Server.RespondToPrefix(HttpMethod.Put, AddSeriesTestData.CoverPath, _ => new HttpResponseMessage(HttpStatusCode.Created));
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Requests that stored a cover
    /// </summary>
    private IReadOnlyList<RecordedRequest> CoverRequests => Server.Requests.Where(request => request.Method == HttpMethod.Put).ToList();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The header shows the cover, every title once, the type, the volume count, the publication status and a link to AniList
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
                                      CoverImageId = coverId,
                                      AniListVolumeCount = 12,
                                      PublicationStatus = PublicationStatus.Hiatus
                                  });

        var cut = await RenderPageAsync();

        Assert.Equal("Romaji", cut.Find("h1").TextContent);
        Assert.Equal($"api/covers/{coverId}", cut.Find("img").GetAttribute("src"));
        Assert.Equal(["Native", "Light novel", "Volumes according to AniList: 12", "Publication status: On hiatus"],
                     cut.FindAll(".media-summary__detail").Select(element => element.TextContent));
        Assert.Equal("https://anilist.co/manga/30002", cut.Find(".media-summary a").GetAttribute("href"));
        Assert.Equal("noopener noreferrer", cut.Find(".media-summary a").GetAttribute("rel"));
        Assert.Contains("This series has no editions yet.", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// Two users with different progress are shown on different volumes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReadersAreShownPerVolume()
    {
        var alice = SyncTestData.CreateUser("Alice", 1);
        var bob = SyncTestData.CreateUser("Bob", 2);
        var edition = CreateEdition(_series, "Edition", 1);

        _collection.Store(_series,
                          edition,
                          SyncTestData.CreateVolume(edition),
                          SyncTestData.CreateVolume(edition, 2),
                          SyncTestData.CreateVolume(edition, 3),
                          alice,
                          bob,
                          SyncTestData.CreateReadingProgress(alice.Id, 30002),
                          SyncTestData.CreateReadingProgress(bob.Id, 30002) with
                                                                            {
                                                                                ProgressVolumes = 1,
                                                                                ListStatus = ReadingListStatus.Paused
                                                                            });

        var cut = await RenderPageAsync();

        Assert.Equal([
                         "1 – Not owned – Read by Alice, Bob",
                         "2 – Not owned – Read by Alice",
                         "3 – Not owned – Currently being read by Alice"
                     ],
                     cut.FindAll(".volume-tile").Select(tile => tile.GetAttribute("title")));
        Assert.Equal(["AB", "A", "A"], cut.FindAll(".volume-readers").Select(readers => string.Concat(readers.TextContent.Where(char.IsLetter))));
    }

    /// <summary>
    /// The header leaves out a volume count or publication status that is not known, while a volume count of 0 is known
    /// </summary>
    /// <param name="volumeCount">Volume count according to AniList</param>
    /// <param name="status">Publication status</param>
    /// <param name="expected">Expected lines of the header</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null, null, new[] { "Manga" })]
    [InlineData(0, null, new[] { "Manga", "Volumes according to AniList: 0" })]
    [InlineData(null, PublicationStatus.Finished, new[] { "Manga", "Publication status: Completed" })]
    public async Task HeaderLeavesOutUnknownValues(int? volumeCount, PublicationStatus? status, string[] expected)
    {
        _collection.Store(_series with
                                  {
                                      AniListVolumeCount = volumeCount,
                                      PublicationStatus = status
                                  });

        var cut = await RenderPageAsync();

        Assert.Equal(expected, cut.FindAll(".media-summary__detail").Select(element => element.TextContent));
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
    /// A failed load is reported with a button that reloads the application, until a later pull succeeds
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LoadFailureOffersReload()
    {
        _collection.Store(_series, _first);

        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        var cut = Render<SeriesDetailPage>(parameters => parameters.Add(page => page.Id, _series.Id));

        Assert.False(await Services.GetRequiredService<SyncService>().PullAsync());

        cut.WaitForAssertion(() => Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal));

        Assert.Equal("Series", cut.Find("h1").TextContent);
        Assert.Empty(cut.FindComponents<LoadingIndicator>());

        ClickButton(cut, "Try again");

        Assert.True(Navigation.History.First().Options.ForceLoad);

        _collection.StubChanges();

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".edition")));
        Assert.Empty(cut.FindAll("[role='alert']"));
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
    /// The grid distinguishes a volume that is not released yet from other ordered ones
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PreOrderedVolumeIsMarked()
    {
        _timeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

        var released = SyncTestData.CreateVolume(_first) with
                                                         {
                                                             Status = VolumeStatus.Ordered,
                                                             ReleaseDate = new DateOnly(2026, 12, 14)
                                                         };
        var unreleased = SyncTestData.CreateVolume(_first, 2) with
                                                              {
                                                                  Status = VolumeStatus.Ordered,
                                                                  ReleaseDate = new DateOnly(2026, 12, 15)
                                                              };

        _collection.Store(_series, _first, released, unreleased);

        var cut = await RenderPageAsync();

        Assert.Equal(["1 – Ordered", "2 – Pre-ordered"], cut.FindAll(".volume-tile").Select(tile => tile.GetAttribute("title")));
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

        await WaitForUnlockAsync(cut);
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
    /// Ordering the selection opens the page that creates an order with the volumes of all editions and changes nothing yet
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SelectedVolumesAreOrdered()
    {
        _collection.Store(_series, _first, _second);

        var volumes = AddVolumes(_first, 1, 2, 3);
        var other = AddVolumes(_second, 1)[0] with
                                              {
                                                  Status = VolumeStatus.Received
                                              };

        _collection.Store(other);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Select volumes");
        FindTile(cut, _second, "1").Click();
        FindTile(cut, _first, "3").Click();
        FindTile(cut, _first, "1").Click();

        ClickButton(cut, "Order selected");

        Assert.EndsWith("/orders/new", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal([volumes[0].Id, volumes[2].Id, other.Id], OrderSelection.Read(Navigation.HistoryEntryState));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The selection can only be ordered if it contains a volume that is not received
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OnlyReceivedVolumesCannotBeOrdered()
    {
        _collection.Store(_series, _first);

        var volumes = AddVolumes(_first, 1, 2);

        _collection.Store(volumes[0] with
                                     {
                                         Status = VolumeStatus.Received
                                     });

        var cut = await RenderPageAsync();

        ClickButton(cut, "Select volumes");

        Assert.True(FindButton(cut, "Order selected").HasAttribute("disabled"));

        FindTile(cut, _first, "1").Click();

        Assert.True(FindButton(cut, "Order selected").HasAttribute("disabled"));

        FindTile(cut, _first, "2").Click();

        Assert.False(FindButton(cut, "Order selected").HasAttribute("disabled"));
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

        await WaitForUnlockAsync(cut);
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

        await WaitForUnlockAsync(cut);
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
        await WaitForUnlockAsync(cut);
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
    /// Several volumes the server did not confirm are shown, and the form is closed. The same commands are sent again later, so no volume is
    /// created twice
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredCommandsAreSentAgain()
    {
        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        _collection.LoseAnswers();
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        ClickButton(cut, "Add several volumes");
        cut.Find("#add-volumes-to").Change("2");
        await WaitForUnlockAsync(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Equal(["1", "2"], GetTiles(cut, _first));
        Assert.Empty(cut.FindAll("#series-detail-problem"));

        _collection.StubCommands(_ => null);
        _collection.StubChanges();

        await ReconnectAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        cut.WaitForAssertion(() => Assert.Equal(["1", "2"], GetTiles(cut, _first)));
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
        await WaitForUnlockAsync(cut);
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
        await WaitForUnlockAsync(cut);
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
        await WaitForUnlockAsync(cut);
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

        await WaitForUnlockAsync(cut);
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
        await WaitForUnlockAsync(cut);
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

        await WaitForUnlockAsync(cut);
        FindButton(FindSection(cut, _first), "Delete edition").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Second"], cut.FindAll(".edition h2").Select(element => element.TextContent)));

        var command = Assert.IsType<DeleteEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((_first.Id, 1L), (command.EntityId, command.BaseVersion));
        Assert.Equal(["1"], GetTiles(cut, _second));
        Assert.Empty(Services.GetRequiredService<CollectionStore>().GetVolumes(_first.Id));
        FindButton(cut, "Add edition");
    }

    /// <summary>
    /// The confirmation mentions the order items that are deleted with the volumes of the edition
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionOfEditionMentionsOrderItems()
    {
        var order = SyncTestData.CreateOrder();

        _collection.Store(_series, _first, _second, order);

        var volumes = AddVolumes(_first, 1, 2);
        var otherVolume = Assert.Single(AddVolumes(_second, 1));

        _collection.Store(SyncTestData.CreateOrderItem(order.Id, volumes[0].Id),
                          SyncTestData.CreateOrderItem(order.Id, volumes[1].Id) with
                                                                                {
                                                                                    DeliveredAt = DateTimeOffset.UnixEpoch
                                                                                },
                          SyncTestData.CreateOrderItem(order.Id, otherVolume.Id));

        var cut = await RenderPageAsync();

        FindButton(FindSection(cut, _first), "Delete edition").Click();

        Assert.Equal(["Delete the edition \"First\" with all its volumes (2)? This cannot be undone.", "This also deletes order items (2). The orders stay, but without these items and their prices."],
                     cut.FindComponent<DeleteEditionConfirmation>().FindAll("p").Select(element => element.TextContent));
    }

    /// <summary>
    /// The confirmation does not mention order items if only a volume of another edition has one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionOfEditionDoesNotMentionOrderItemsOfOtherEdition()
    {
        var order = SyncTestData.CreateOrder();

        _collection.Store(_series, _first, _second, order);
        AddVolumes(_first, 1, 2);

        var otherVolume = Assert.Single(AddVolumes(_second, 1));

        _collection.Store(SyncTestData.CreateOrderItem(order.Id, otherVolume.Id));

        var cut = await RenderPageAsync();

        FindButton(FindSection(cut, _first), "Delete edition").Click();

        Assert.Equal(["Delete the edition \"First\" with all its volumes (2)? This cannot be undone."],
                     cut.FindComponent<DeleteEditionConfirmation>().FindAll("p").Select(element => element.TextContent));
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

        await AdvanceAsync(cut, _lockDuration - TimeSpan.FromMilliseconds(1));

        ClickButton(cut, "Delete edition");

        Assert.Empty(_collection.SentCommands);

        // The delay starts anew each time the confirmation is opened.
        ClickButton(cut, "Cancel");
        ClickButton(cut, "Delete edition");

        await AdvanceAsync(cut, TimeSpan.FromMilliseconds(1));

        Assert.True(FindButton(cut, "Delete edition").HasAttribute("disabled"));

        await WaitForUnlockAsync(cut);
        ClickButton(cut, "Delete edition");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".edition")));
        Assert.IsType<DeleteEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
    }

    /// <summary>
    /// The button that adds a volume can appear under the finger that closed a form or the selection, so a double tap must not add one.
    /// Afterwards every tap adds a volume.
    /// </summary>
    /// <param name="button">Button that replaces the actions</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("Select volumes")]
    [InlineData("Add several volumes")]
    [InlineData("Edit edition")]
    [InlineData("Delete edition")]
    [InlineData("Add edition")]
    [InlineData("Edit series")]
    [InlineData("Change cover")]
    [InlineData("Delete series")]
    public async Task DoubleTapOnCancelDoesNotAddVolume(string button)
    {
        _collection.Store(_series, _first);
        AddVolumes(_first, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, button);
        await AdvanceAsync(cut, _lockDuration);
        ClickButton(cut, "Cancel");
        ClickButton(cut, "Add volume 2");

        Assert.Empty(_collection.SentCommands);
        Assert.True(FindButton(cut, "Add volume 2").HasAttribute("disabled"));

        await AdvanceAsync(cut, _lockDuration - TimeSpan.FromMilliseconds(1));

        ClickButton(cut, "Add volume 2");

        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);

        await FindButton(cut, "Add volume 2").ClickAsync();
        await FindButton(cut, "Add volume 3").ClickAsync();

        Assert.Equal([2m, 3m], _collection.SentCommands.Select(commands => Assert.IsType<CreateVolumeCommand>(Assert.Single(commands)).Number));
    }

    /// <summary>
    /// The button that adds a volume can appear under the finger that saved a form, so a double tap must not add one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnSaveDoesNotAddVolume()
    {
        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit edition");
        await WaitForUnlockAsync(cut);

        await cut.Find("form").SubmitAsync();
        await FindButton(cut, "Add volume 1").ClickAsync();

        Assert.IsType<UpdateEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
    }

    /// <summary>
    /// The button that adds a volume to another edition can appear under the finger that deleted an edition, so a double tap must not add
    /// one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnConfirmationDoesNotAddVolume()
    {
        _collection.Store(_series, _first, _second);

        var cut = await RenderPageAsync();

        FindButton(FindSection(cut, _first), "Delete edition").Click();
        await WaitForUnlockAsync(cut);

        await FindButton(cut, "Delete edition").ClickAsync();
        await FindButton(cut, "Add volume 1").ClickAsync();

        Assert.IsType<DeleteEditionCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
    }

    /// <summary>
    /// The bar with the statuses covers the page, so the button that adds a volume can appear under the finger that changed the status
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnStatusDoesNotAddVolume()
    {
        _collection.Store(_series, _first);
        AddVolumes(_first, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Select volumes");
        FindTile(cut, _first, "1").Click();
        await WaitForUnlockAsync(cut);

        await FindButton(cut, "Received").ClickAsync();
        await FindButton(cut, "Add volume 2").ClickAsync();

        Assert.IsType<SetVolumeStatusCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
    }

    /// <summary>
    /// A volume the server did not confirm is shown, and the button then offers the next one. The repetition does not add a volume twice, although
    /// the server has already stored it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredVolumeIsNotAddedTwice()
    {
        _collection.Store(_series, _first);

        var cut = await RenderPageAsync();

        _collection.LoseAnswers();

        await FindButton(cut, "Add volume 1").ClickAsync();

        cut.WaitForAssertion(() => Assert.False(cut.Find("fieldset").HasAttribute("disabled")));
        Assert.Equal(["1"], GetTiles(cut, _first));

        _collection.StubCommands(_ => null);

        await FindButton(cut, "Add volume 2").ClickAsync();
        await Polling.UntilAsync(() => Services.GetRequiredService<CollectionStore>().WaitingCount == 0);

        Assert.Equal(_collection.SentCommands[0][0], _collection.SentCommands[1][0]);
        cut.WaitForAssertion(() => Assert.Equal(["1", "2"], GetTiles(cut, _first)));
        Assert.Equal(2, Services.GetRequiredService<CollectionStore>().GetVolumes(_first.Id).Count);
    }

    /// <summary>
    /// The button that saves can appear under the finger that opened the form or started the selection, so a double tap must not save.
    /// Closing is possible at once.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnOpeningButtonDoesNotSave()
    {
        _collection.Store(_series, _first);
        AddVolumes(_first, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit edition");

        Assert.True(FindButton(cut, "Save").HasAttribute("disabled"));
        Assert.False(FindButton(cut, "Cancel").HasAttribute("disabled"));

        await cut.Find("form").SubmitAsync();

        ClickButton(cut, "Cancel");
        ClickButton(cut, "Add several volumes");

        Assert.True(FindButton(cut, "Add").HasAttribute("disabled"));

        cut.Find("#add-volumes-to").Change("3");

        await cut.Find("form").SubmitAsync();

        ClickButton(cut, "Cancel");
        ClickButton(cut, "Select volumes");
        FindTile(cut, _first, "1").Click();

        Assert.True(FindButton(cut, "Received").HasAttribute("disabled"));

        await FindButton(cut, "Received").ClickAsync();

        Assert.False(FindButton(cut, "Cancel").HasAttribute("disabled"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The page itself can appear under the finger that opened it, for example after a series was added, so a double tap must not add a
    /// volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapThatOpensPageDoesNotAddVolume()
    {
        _collection.Store(_series, _first);

        await PullAsync();

        var cut = Render<SeriesDetailPage>(parameters => parameters.Add(page => page.Id, _series.Id));

        await FindButton(cut, "Add volume 1").ClickAsync();

        Assert.Empty(_collection.SentCommands);
        Assert.True(FindButton(cut, "Add volume 1").HasAttribute("disabled"));

        await WaitForUnlockAsync(cut);

        await FindButton(cut, "Add volume 1").ClickAsync();

        Assert.Single(_collection.SentCommands);
    }

    /// <summary>
    /// A series created before the collection could be loaded is known while the failed load is reported. The editions replace the
    /// report in place, so a tap on "Try again" must not add a volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TapOnReloadDoesNotAddVolumeWhenCollectionArrives()
    {
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        await Services.GetRequiredService<CommandDispatcher>()
                      .DispatchAsync([
                                         new CreateSeriesCommand
                                         {
                                             EntityId = _series.Id,
                                             BaseVersion = 0,
                                             AniListMediaId = _series.AniListMediaId,
                                             Type = _series.Type,
                                             TitleRomaji = _series.TitleRomaji
                                         },
                                         new CreateEditionCommand
                                         {
                                             EntityId = _first.Id,
                                             BaseVersion = 0,
                                             SeriesId = _series.Id,
                                             Name = _first.Name,
                                             Language = _first.Language
                                         }
                                     ]);

        var cut = Render<SeriesDetailPage>(parameters => parameters.Add(page => page.Id, _series.Id));

        await WaitForUnlockAsync(cut);

        Assert.NotNull(FindButton(cut, "Try again"));

        _collection.StubChanges();

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".edition")));

        await FindButton(cut, "Add volume 1").ClickAsync();

        // Only the creation of the series has been sent.
        Assert.Single(_collection.SentCommands);

        await WaitForUnlockAsync(cut);

        await FindButton(cut, "Add volume 1").ClickAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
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

        await WaitForUnlockAsync(cut);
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
    /// The values of a series can be changed, but not its cover, editions and volumes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesIsEdited()
    {
        var coverId = Guid.CreateVersion7();

        _collection.Store(_series with
                                  {
                                      Version = 3,
                                      Type = SeriesType.LightNovel,
                                      TitleRomaji = "Romaji",
                                      TitleEnglish = "English",
                                      TitleNative = "Native",
                                      CoverImageId = coverId,
                                      AniListVolumeCount = 12,
                                      PublicationStatus = PublicationStatus.Hiatus
                                  },
                          _first);
        AddVolumes(_first, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit series");

        Assert.Equal(["English", "Native", "Light novel", "Volumes according to AniList: 12", "Publication status: On hiatus"],
                     cut.FindAll(".media-summary__detail").Select(element => element.TextContent));
        Assert.NotNull(cut.Find("form").Closest("section.card")?.QuerySelector(".media-summary"));
        Assert.Equal(["LightNovel", "Romaji", "English", "Native", "12", "Hiatus"],
                     new[] { "type", "title-romaji", "title-english", "title-native", "volume-count", "publication-status" }.Select(field => cut.Find($"#series-form-{field}").GetAttribute("value")));

        cut.Find("#series-form-type").Change("Manga");
        cut.Find("#series-form-title-romaji").Change(" New romaji ");
        cut.Find("#series-form-title-english").Change("  ");
        cut.Find("#series-form-title-native").Change("New native");
        cut.Find("#series-form-volume-count").Change(string.Empty);
        cut.Find("#series-form-publication-status").Change(string.Empty);
        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        var command = GetSentCommand<UpdateSeriesCommand>();

        Assert.Equal((_series.Id, 3L), (command.EntityId, command.BaseVersion));
        Assert.Equal((SeriesType.Manga, "New romaji", null, "New native", null, null),
                     (command.Type, command.TitleRomaji, command.TitleEnglish, command.TitleNative, command.AniListVolumeCount, command.PublicationStatus));
        Assert.Empty(cut.FindAll("form"));
        Assert.Equal("New romaji", cut.Find("h1").TextContent);
        Assert.Equal(["New native", "Manga"], cut.FindAll(".media-summary__detail").Select(element => element.TextContent));
        Assert.Equal($"api/covers/{coverId}", cut.Find("img").GetAttribute("src"));
        Assert.Equal(["1"], GetTiles(cut, _first));
        Assert.Empty(cut.FindAll("#series-detail-problem"));
    }

    /// <summary>
    /// The header shows a changed volume count and publication status as soon as the form is saved
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangedDetailsAreShownInHeader()
    {
        _collection.Store(_series with
                                  {
                                      AniListVolumeCount = 12,
                                      PublicationStatus = PublicationStatus.Hiatus
                                  });

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit series");
        cut.Find("#series-form-volume-count").Change("14");
        cut.Find("#series-form-publication-status").Change("Finished");
        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        Assert.Equal(["Manga", "Volumes according to AniList: 14", "Publication status: Completed"],
                     cut.FindAll(".media-summary__detail").Select(element => element.TextContent));
    }

    /// <summary>
    /// If another user changes the series while its form is open, the entered values stay and the update is based on the version the
    /// user has seen, so that the server recognizes the conflict
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesEditIsBasedOnVersionShown()
    {
        _collection.Store(_series);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit series");
        cut.Find("#series-form-title-english").Change("Entered");

        _collection.Store(_series with
                                  {
                                      Version = 2,
                                      TitleRomaji = "Other user"
                                  });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("Other user", cut.Find("h1").TextContent));
        Assert.Equal("Series", cut.Find("#series-form-title-romaji").GetAttribute("value"));
        Assert.Equal("Entered", cut.Find("#series-form-title-english").GetAttribute("value"));

        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        var command = GetSentCommand<UpdateSeriesCommand>();

        Assert.Equal((1L, "Series", "Entered"), (command.BaseVersion, command.TitleRomaji, command.TitleEnglish));
    }

    /// <summary>
    /// Invalid values of the series are reported at their field, and nothing is sent
    /// </summary>
    /// <param name="field">Field</param>
    /// <param name="value">Entered value</param>
    /// <param name="repetitions">Number of repetitions of the value</param>
    /// <param name="expected">Expected error</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("title-romaji", " ", 1, "Enter a title with at most 500 characters.")]
    [InlineData("title-romaji", "a", 501, "Enter a title with at most 500 characters.")]
    [InlineData("title-english", "a", 501, "The title must have at most 500 characters.")]
    [InlineData("title-native", "a", 501, "The title must have at most 500 characters.")]
    [InlineData("volume-count", "-1", 1, "Enter a whole number of 0 or more, or leave the field empty.")]
    [InlineData("volume-count", "x", 1, "Enter a whole number of 0 or more, or leave the field empty.")]
    public async Task InvalidSeriesIsNotSent(string field, string value, int repetitions, string expected)
    {
        _collection.Store(_series);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit series");
        cut.Find($"#series-form-{field}").Change(string.Concat(Enumerable.Repeat(value, repetitions)));
        await WaitForUnlockAsync(cut);

        Assert.Empty(cut.FindAll("[role=alert]"));

        await cut.Find("form").SubmitAsync();

        var error = Assert.Single(cut.FindAll("[role=alert]"));

        Assert.Equal(expected, error.TextContent);
        Assert.NotNull(error.Closest(".form__field")?.QuerySelector($"#series-form-{field}"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A series is deleted with its editions and volumes only after a confirmation, which then opens the collection
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesIsDeletedAfterConfirmation()
    {
        _collection.Store(_series with
                                  {
                                      Version = 5
                                  },
                          _first,
                          _second);
        AddVolumes(_first, 1, 2);
        AddVolumes(_second, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete series");

        Assert.Contains("Delete \"Series\" with all its editions (2) and volumes (3)? This cannot be undone.", cut.Find("fieldset").TextContent, StringComparison.Ordinal);

        ClickButton(cut, "Cancel");

        Assert.DoesNotContain("This cannot be undone.", cut.Markup, StringComparison.Ordinal);

        ClickButton(cut, "Delete series");
        await WaitForUnlockAsync(cut);

        Assert.Empty(_collection.SentCommands);
        Assert.Empty(Navigation.History);

        await FindButton(cut, "Delete series").ClickAsync();

        var command = GetSentCommand<DeleteSeriesCommand>();

        Assert.Equal((_series.Id, 5L), (command.EntityId, command.BaseVersion));
        AssertCollectionOpened();
    }

    /// <summary>
    /// The confirmation mentions the order items that are deleted with the volumes of all editions
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionOfSeriesMentionsOrderItems()
    {
        var order = SyncTestData.CreateOrder();
        var otherEdition = CreateEdition(AddOtherSeries(), "Ordered", 2);

        _collection.Store(_series, _first, _second, otherEdition, order);

        var volumes = AddVolumes(_first, 1, 2);
        var secondVolume = Assert.Single(AddVolumes(_second, 1));
        var otherVolume = Assert.Single(AddVolumes(otherEdition, 1));

        _collection.Store(SyncTestData.CreateOrderItem(order.Id, volumes[1].Id),
                          SyncTestData.CreateOrderItem(order.Id, secondVolume.Id),
                          SyncTestData.CreateOrderItem(order.Id, otherVolume.Id));

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete series");

        Assert.Equal(["Delete \"Series\" with all its editions (2) and volumes (3)? This cannot be undone.", "This also deletes order items (2). The orders stay, but without these items and their prices."],
                     cut.FindComponent<DeleteSeriesConfirmation>().FindAll("p").Select(element => element.TextContent));
    }

    /// <summary>
    /// The confirmation does not mention order items if only a volume of another series has one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionOfSeriesDoesNotMentionOrderItemsOfOtherSeries()
    {
        var order = SyncTestData.CreateOrder();
        var otherEdition = CreateEdition(AddOtherSeries(), "Ordered", 2);

        _collection.Store(_series, _first, _second, otherEdition, order);
        AddVolumes(_first, 1, 2);
        AddVolumes(_second, 1);

        var otherVolume = Assert.Single(AddVolumes(otherEdition, 1));

        _collection.Store(SyncTestData.CreateOrderItem(order.Id, otherVolume.Id));

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete series");

        Assert.Equal(["Delete \"Series\" with all its editions (2) and volumes (3)? This cannot be undone."],
                     cut.FindComponent<DeleteSeriesConfirmation>().FindAll("p").Select(element => element.TextContent));
    }

    /// <summary>
    /// The series is hidden before the server has confirmed its deletion, which must not be reported as a missing series
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RunningDeletionShowsLoadingIndicator()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();

        _collection.Store(_series);

        var cut = await RenderPageAsync();

        Server.RespondAsync(HttpMethod.Post, CollectionServerStub.CommandsPath, _ => answer.Task);

        ClickButton(cut, "Delete series");
        await WaitForUnlockAsync(cut);

        var click = FindButton(cut, "Delete series").ClickAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindComponents<LoadingIndicator>()));
        Assert.DoesNotContain("This series is not part of the collection.", cut.Markup, StringComparison.Ordinal);

        answer.SetResult(_collection.CreateResponse(_collection.SentCommands[^1], _ => null));

        await click;

        AssertCollectionOpened();
    }

    /// <summary>
    /// If the answer to a deletion is lost, but the collection already shows it, there is nothing to repeat
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredDeletionOpensCollection()
    {
        _collection.Store(_series, _first);
        _collection.LoseAnswers();

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete series");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete series").ClickAsync();

        GetSentCommand<DeleteSeriesCommand>();
        AssertCollectionOpened();
    }

    /// <summary>
    /// A deletion the server did not answer counts as done: the page opens the collection, and the same command is sent again later
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredDeletionOfStoredSeriesOpensCollection()
    {
        _collection.Store(_series, _first);

        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete series");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete series").ClickAsync();

        cut.WaitForAssertion(AssertCollectionOpened);

        _collection.StubCommands(_ => null);

        await ReconnectAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.IsType<DeleteSeriesCommand>(Assert.Single(_collection.SentCommands[1]));
    }

    /// <summary>
    /// A change of the series the server did not answer counts as done. The same command is sent again later
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredSeriesEditIsSentAgain()
    {
        _collection.Store(_series, _first);

        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit series");
        cut.Find("#series-form-title-romaji").Change("Changed");
        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));
        Assert.Equal("Changed", cut.Find("h1").TextContent);
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("#series-detail-problem"));

        _collection.StubCommands(_ => null);

        await ReconnectAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.IsType<UpdateSeriesCommand>(Assert.Single(_collection.SentCommands[1]));
        Assert.Equal("Changed", cut.Find("h1").TextContent);
    }

    /// <summary>
    /// The button that confirms the deletion can appear under the finger that opened the confirmation, so a double tap must not delete
    /// the series
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotDeleteSeries()
    {
        _collection.Store(_series);

        var cut = await RenderPageAsync();

        await FindButton(cut, "Delete series").ClickAsync();
        await FindButton(cut, "Delete series").ClickAsync();

        Assert.Empty(_collection.SentCommands);
        Assert.True(FindButton(cut, "Delete series").HasAttribute("disabled"));
        Assert.False(FindButton(cut, "Cancel").HasAttribute("disabled"));
    }

    /// <summary>
    /// The button that saves can appear under the finger that opened the form of the series, so a double tap must not save
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnEditSeriesDoesNotSave()
    {
        _collection.Store(_series);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit series");

        Assert.True(FindButton(cut, "Save").HasAttribute("disabled"));
        Assert.False(FindButton(cut, "Cancel").HasAttribute("disabled"));

        await cut.Find("form").SubmitAsync();

        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// While a form of the series is open, neither the page nor its editions offer other actions
    /// </summary>
    /// <param name="button">Button that opens the form</param>
    /// <param name="expected">Expected buttons</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("Edit series", new[] { "Cancel", "Save" })]
    [InlineData("Change cover", new[] { UseAniListCoverText, "Cancel" })]
    [InlineData("Delete series", new[] { "Cancel", "Delete series" })]
    public async Task FormOfSeriesHidesOtherActions(string button, string[] expected)
    {
        _collection.Store(_series, _first);
        AddVolumes(_first, 1);

        var cut = await RenderPageAsync();

        ClickButton(cut, button);

        Assert.Equal(expected, cut.FindAll("button").Select(element => element.TextContent.Trim()));

        ClickButton(cut, "Cancel");

        FindButton(cut, button);
        FindButton(cut, "Select volumes");
        FindButton(cut, "Edit edition");
    }

    /// <summary>
    /// A chosen file is stored as it is, then assigned by a command and shown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UploadedCoverIsAssigned()
    {
        _collection.Store(_series with
                                  {
                                      Version = 4
                                  });

        var cut = await RenderCoverFormAsync();

        Assert.Equal("Upload cover", cut.Find(".file-button").TextContent.Trim());
        Assert.Equal("JPEG, PNG or WebP. Images above 5 MB are scaled down.", cut.Find("#series-detail-cover-hint").TextContent);
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() == "Remove cover");

        ChooseCover(cut);

        var upload = Assert.Single(CoverRequests);
        var command = GetSentCommand<SetSeriesCoverCommand>();

        Assert.NotNull(upload.Content);
        Assert.Equal(_image, upload.Content);
        Assert.Equal("image/jpeg", upload.ContentType);
        Assert.StartsWith(CoversPath, upload.Path, StringComparison.Ordinal);
        Assert.Equal((_series.Id, 4L, GetCoverId(upload)), (command.EntityId, command.BaseVersion, command.CoverImageId));
        AssertCoverSaved(cut, command.CoverImageId);
    }

    /// <summary>
    /// A photo above the limit of the server is stored as the browser has scaled it down, then assigned like every other cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LargePhotoIsStoredScaledDown()
    {
        JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction, _ => true).SetResult(_image);
        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();

        ChooseCover(cut, new byte[CoverLimits.MaxImageSize + 1], "image/png");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("img")));

        var upload = Assert.Single(CoverRequests);
        var command = GetSentCommand<SetSeriesCoverCommand>();

        Assert.NotNull(upload.Content);
        Assert.Equal(_image, upload.Content);
        Assert.Equal("image/jpeg", upload.ContentType);
        Assert.Equal((_series.Id, 1L, GetCoverId(upload)), (command.EntityId, command.BaseVersion, command.CoverImageId));
        AssertCoverSaved(cut, command.CoverImageId);
    }

    /// <summary>
    /// Every chosen file is a new image, because browsers keep a stored one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReplacedCoverHasNewIdentifier()
    {
        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();

        ChooseCover(cut);
        ClickButton(cut, "Change cover");

        Assert.Equal("Replace cover", cut.Find(".file-button").TextContent.Trim());

        ChooseCover(cut);

        Assert.Equal(2, CoverRequests.Select(GetCoverId).Distinct().Count());
        AssertCoverSaved(cut, GetCoverId(CoverRequests[1]));
    }

    /// <summary>
    /// The cover can be removed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverIsRemoved()
    {
        StoreSeriesWithCover();

        var cut = await RenderCoverFormAsync();

        await FindButton(cut, "Remove cover").ClickAsync();

        var command = GetSentCommand<SetSeriesCoverCommand>();

        Assert.Equal((_series.Id, 1L, null), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Empty(CoverRequests);
        AssertCoverSaved(cut, null);
    }

    /// <summary>
    /// Cancelling the file chooser raises the same event as choosing a file, but must not change anything
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancelledFileChooserChangesNothing()
    {
        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();
        var markup = cut.Markup;

        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([])));

        cut.MarkupMatches(markup);
        Assert.Empty(CoverRequests);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A file that cannot be a cover is reported and not assigned; an obvious one, or a large one the browser cannot read as an image, is not even sent.
    /// The form stays open for another try
    /// </summary>
    /// <param name="size">Size of the file</param>
    /// <param name="expectedUploads">Expected number of requests</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(CoverLimits.MaxImageSize + 1, 0)]
    [InlineData(5, 1)]
    public async Task RefusedCoverIsNotAssigned(int size, int expectedUploads)
    {
        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.UnsupportedMediaType));
        JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction, _ => true).SetResult(null);
        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();

        ChooseCover(cut, new byte[size]);

        await AssertCoverNotSavedAsync(cut, CoverRefusedText);
        Assert.Equal(expectedUploads, CoverRequests.Count);

        // The page has shown the refusal, so the notice does not repeat it.
        Assert.Empty(Services.GetRequiredService<CollectionStore>().Refusals);
    }

    /// <summary>
    /// While an upload fails, the form is closed and the page shows the previous cover with a hint. The same image is uploaded again later, and
    /// the cover is then assigned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedUploadIsRepeated()
    {
        var store = Services.GetRequiredService<CollectionStore>();
        var previousCoverId = StoreSeriesWithCover();

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var cut = await RenderCoverFormAsync();

        ChooseCover(cut);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#series-detail-cover")));
        Assert.Equal("The new cover is shown here as soon as it has been uploaded.", cut.Find("#series-detail-cover-waiting").TextContent);
        Assert.Equal($"api/covers/{previousCoverId}", cut.Find("img").GetAttribute("src"));
        Assert.Empty(cut.FindAll("#series-detail-problem"));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Empty(_collection.SentCommands);

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.Created));

        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        await Polling.UntilAsync(() => store.WaitingCount == 0);

        Assert.Equal(2, CoverRequests.Count);
        Assert.Equal(CoverRequests[0].Path, CoverRequests[1].Path);

        var coverId = GetSentCommand<SetSeriesCoverCommand>().CoverImageId;

        Assert.Equal($"{CoversPath}{coverId}", CoverRequests[1].Path);
        cut.WaitForAssertion(() => Assert.Equal($"api/covers/{coverId}", cut.Find("img").GetAttribute("src")));
        Assert.Empty(cut.FindAll("#series-detail-cover-waiting"));
    }

    /// <summary>
    /// If the server refuses a cover after the user has left the page, the refusal is kept for the notice, which names the series and the reason
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RefusalAfterLeavingPageIsReported()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        _collection.Store(_series);
        Server.RespondToPrefixAsync(HttpMethod.Put,
                                    CoversPath,
                                    _ =>
                                    {
                                        requested.TrySetResult();

                                        return answer.Task;
                                    });

        var cut = await RenderCoverFormAsync();
        var upload = Task.Run(() => ChooseCover(cut), Xunit.TestContext.Current.CancellationToken);

        await requested.Task.WaitAsync(_requestTimeout, Xunit.TestContext.Current.CancellationToken);
        await DisposeComponentsAsync();

        answer.SetResult(new HttpResponseMessage(HttpStatusCode.UnsupportedMediaType));

        await upload;

        AssertRefusal(OutboxRefusalReason.CoverUnsupported, "The cover was not accepted because the file is not a JPEG, PNG or WebP image.");
        Assert.Single(CoverRequests);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// Leaving the page while a large photo is being prepared can make reading it fail. Nothing was sent, but the user is told about it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreadableCoverAfterLeavingPageIsReported()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scaling = JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction,
                                               _ =>
                                               {
                                                   requested.TrySetResult();

                                                   return true;
                                               });

        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();
        var upload = Task.Run(() => ChooseCover(cut, new byte[CoverLimits.MaxImageSize + 1]), Xunit.TestContext.Current.CancellationToken);

        await requested.Task.WaitAsync(_requestTimeout, Xunit.TestContext.Current.CancellationToken);
        await DisposeComponentsAsync();

        scaling.SetResult(null);

        await upload;

        AssertRefusal(OutboxRefusalReason.CoverUnreadable, "The cover was not saved because the image could not be read");
        Assert.Empty(CoverRequests);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// One tap stores the current cover of the linked medium and assigns it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AniListCoverIsAssigned()
    {
        StoreSeriesWithCover();

        var cut = await RenderCoverFormAsync();

        await FindButton(cut, UseAniListCoverText).ClickAsync();

        var request = Assert.Single(CoverRequests);
        var command = GetSentCommand<SetSeriesCoverCommand>();

        Assert.StartsWith($"{AddSeriesTestData.CoverPath}/", request.Path, StringComparison.Ordinal);
        Assert.Equal((_series.Id, 1L, GetCoverId(request)), (command.EntityId, command.BaseVersion, command.CoverImageId));
        AssertCoverSaved(cut, command.CoverImageId);
    }

    /// <summary>
    /// If AniList does not know the medium or does not provide its image, this is reported, and the form stays open
    /// </summary>
    /// <param name="isKnown">Whether AniList knows the medium</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingAniListCoverIsReported(bool isKnown)
    {
        if (isKnown)
        {
            Server.RespondToPrefix(HttpMethod.Put, AddSeriesTestData.CoverPath, _ => new HttpResponseMessage(HttpStatusCode.BadGateway));
        }
        else
        {
            Server.Respond(HttpMethod.Get, MediaPath, HttpStatusCode.NotFound);
        }

        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();

        await FindButton(cut, UseAniListCoverText).ClickAsync();

        await AssertCoverNotSavedAsync(cut, CoverUnavailableText);
    }

    /// <summary>
    /// If the lookup fails, this is reported, and the next try can succeed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedAniListCoverIsReported()
    {
        Server.Respond(HttpMethod.Get, MediaPath, HttpStatusCode.ServiceUnavailable);
        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();

        await FindButton(cut, UseAniListCoverText).ClickAsync();

        await AssertCoverNotSavedAsync(cut, CoverNotLoadedText);

        Server.Respond(HttpMethod.Get, MediaPath, HttpStatusCode.OK, AddSeriesTestData.CreateMedia());

        await FindButton(cut, UseAniListCoverText).ClickAsync();

        AssertCoverSaved(cut, GetSentCommand<SetSeriesCoverCommand>().CoverImageId);
    }

    /// <summary>
    /// While offline, the button that takes the cover from AniList is disabled and the reason is shown, but the other ways stay available
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AniListCoverIsDisabledWhileOffline()
    {
        StoreSeriesWithCover();

        var connectivity = Services.GetRequiredService<ConnectivityService>();
        var cut = await RenderCoverFormAsync();

        Assert.Empty(cut.FindAll("[role=status]"));

        await cut.InvokeAsync(() => connectivity.OnConnectivityChanged(false));

        cut.WaitForAssertion(() => Assert.Equal("You are offline. This feature needs a connection to the server.", cut.Find("[role=status]").TextContent));
        Assert.True(FindButton(cut, UseAniListCoverText).HasAttribute("disabled"));
        Assert.False(FindButton(cut, "Remove cover").HasAttribute("disabled"));
        Assert.False(cut.Find("#series-detail-cover").HasAttribute("disabled"));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));

        await cut.InvokeAsync(() => connectivity.OnConnectivityChanged(true));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[role=status]")));
        Assert.False(FindButton(cut, UseAniListCoverText).HasAttribute("disabled"));
    }

    /// <summary>
    /// The button that takes the cover from AniList can appear under the finger that opened the form, so a double tap must not replace
    /// the cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotLoadAniListCover()
    {
        StoreSeriesWithCover();

        var cut = await RenderPageAsync();

        await FindButton(cut, "Change cover").ClickAsync();
        await FindButton(cut, UseAniListCoverText).ClickAsync();

        Assert.True(FindButton(cut, UseAniListCoverText).HasAttribute("disabled"));
        Assert.DoesNotContain(Server.Requests, request => request.Path == MediaPath);
        Assert.Empty(CoverRequests);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The button that removes the cover can appear under the finger that opened the form, so a double tap must not remove it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotRemoveCover()
    {
        StoreSeriesWithCover();

        var cut = await RenderPageAsync();

        await FindButton(cut, "Change cover").ClickAsync();
        await FindButton(cut, "Remove cover").ClickAsync();

        Assert.True(FindButton(cut, "Remove cover").HasAttribute("disabled"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The button that removes the cover can appear under the finger while the form is open, because another user has assigned a cover, so
    /// a tap at that moment must not remove it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TapDoesNotRemoveCoverAssignedInMeantime()
    {
        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();

        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() == "Remove cover");

        var coverId = Guid.CreateVersion7();

        _collection.Store(_series with
                                  {
                                      Version = 2,
                                      CoverImageId = coverId
                                  });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.True(FindButton(cut, "Remove cover").HasAttribute("disabled")));

        await FindButton(cut, "Remove cover").ClickAsync();

        Assert.Empty(_collection.SentCommands);
        Assert.Equal($"api/covers/{coverId}", cut.Find("img").GetAttribute("src"));

        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Remove cover").ClickAsync();

        Assert.Equal((2L, null), (GetSentCommand<SetSeriesCoverCommand>().BaseVersion, GetSentCommand<SetSeriesCoverCommand>().CoverImageId));
    }

    /// <summary>
    /// A chosen cover is also assigned if the user leaves the page before it is stored
    /// </summary>
    /// <param name="isUpload">Whether the cover is uploaded instead of taken from AniList</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CoverChosenBeforeLeavingIsAssigned(bool isUpload)
    {
        _collection.Store(_series);

        var (requested, answer) = DelayCover(isUpload);

        var cut = await RenderCoverFormAsync();
        var change = StartCoverChange(cut, isUpload);

        await requested.WaitAsync(_requestTimeout, Xunit.TestContext.Current.CancellationToken);
        await DisposeComponentsAsync();

        answer.SetResult();

        await change;

        var command = GetSentCommand<SetSeriesCoverCommand>();

        Assert.Equal((_series.Id, 1L, GetCoverId(Assert.Single(CoverRequests))), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Equal(command.CoverImageId, Services.GetRequiredService<CollectionStore>().FindSeries(_series.Id)?.CoverImageId);
    }

    /// <summary>
    /// A large photo is also scaled down, stored and assigned if the user leaves the page while the browser scales it down
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LargePhotoChosenBeforeLeavingIsAssigned()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scaling = JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction,
                                               _ =>
                                               {
                                                   requested.TrySetResult();

                                                   return true;
                                               });

        _collection.Store(_series);

        var cut = await RenderCoverFormAsync();
        var change = StartCoverChange(cut, true, new byte[CoverLimits.MaxImageSize + 1]);

        await requested.Task.WaitAsync(_requestTimeout, Xunit.TestContext.Current.CancellationToken);
        await DisposeComponentsAsync();

        Assert.Empty(CoverRequests);

        scaling.SetResult(_image);

        await change;

        var upload = Assert.Single(CoverRequests);
        var command = GetSentCommand<SetSeriesCoverCommand>();

        Assert.NotNull(upload.Content);
        Assert.Equal(_image, upload.Content);
        Assert.Equal((_series.Id, 1L, GetCoverId(upload)), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Equal(command.CoverImageId, Services.GetRequiredService<CollectionStore>().FindSeries(_series.Id)?.CoverImageId);
    }

    /// <summary>
    /// A chosen cover is assigned to the series for which it was chosen, and the series shown by then is not disturbed
    /// </summary>
    /// <param name="isUpload">Whether the cover is uploaded instead of taken from AniList</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CoverChosenBeforeOpeningOtherSeriesIsAssigned(bool isUpload)
    {
        _collection.Store(_series);

        var other = AddOtherSeries();
        var (requested, answer) = DelayCover(isUpload);

        var cut = await RenderCoverFormAsync();
        var change = StartCoverChange(cut, isUpload);

        await requested.WaitAsync(_requestTimeout, Xunit.TestContext.Current.CancellationToken);

        ShowSeries(cut, other);
        ClickButton(cut, "Edit series");

        answer.SetResult();

        await change;

        var command = GetSentCommand<SetSeriesCoverCommand>();

        Assert.Equal((_series.Id, 1L, GetCoverId(Assert.Single(CoverRequests))), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Equal("Other", cut.Find("h1").TextContent);
        Assert.Single(cut.FindAll("#series-form-title-romaji"));
        Assert.Empty(cut.FindAll("#series-detail-problem"));
        Assert.Null(Services.GetRequiredService<CollectionStore>().FindSeries(other.Id)?.CoverImageId);
    }

    /// <summary>
    /// If the server does not know the cover, the change is reported as not saved instead of blaming a deleted entry, and the previous
    /// cover is shown again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedCoverIsReported()
    {
        var coverId = StoreSeriesWithCover();

        _collection.StubCommands(_ => SyncCommandError.CoverNotFound);

        var cut = await RenderCoverFormAsync();

        ChooseCover(cut);

        AssertProblem(cut, NotSavedText);
        GetSentCommand<SetSeriesCoverCommand>();
        Assert.Equal($"api/covers/{coverId}", cut.Find("img").GetAttribute("src"));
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
    /// Gets the identifier under which a cover was stored
    /// </summary>
    /// <param name="request">Request that stored the cover</param>
    /// <returns>The identifier</returns>
    private static Guid? GetCoverId(RecordedRequest request)
    {
        return Guid.Parse(request.Path[(request.Path.LastIndexOf('/') + 1)..]);
    }

    /// <summary>
    /// Chooses an image as cover and waits until it is saved or refused
    /// </summary>
    /// <param name="cut">Rendered page showing the form of the cover</param>
    /// <param name="content">Content of the file, or <see langword="null"/> for an image</param>
    /// <param name="contentType">Content type reported by the browser</param>
    private static void ChooseCover(IRenderedComponent<SeriesDetailPage> cut, byte[]? content = null, string contentType = "image/jpeg")
    {
        cut.FindComponent<InputFile>()
           .UploadFiles(InputFileContent.CreateFromBinary(content ?? _image, "cover.jpg", contentType: contentType));
    }

    /// <summary>
    /// Changes the cover without waiting for the outcome
    /// </summary>
    /// <param name="cut">Rendered page showing the form of the cover</param>
    /// <param name="isUpload">Whether the cover is uploaded instead of taken from AniList</param>
    /// <param name="content">Content of the uploaded file, or <see langword="null"/> for an image</param>
    /// <returns>A <see cref="Task"/> that ends when the page has finished the change</returns>
    private static Task StartCoverChange(IRenderedComponent<SeriesDetailPage> cut, bool isUpload, byte[]? content = null)
    {
        // Choosing a file blocks until the page has handled the event completely.
        return isUpload
                   ? Task.Run(() => ChooseCover(cut, content), Xunit.TestContext.Current.CancellationToken)
                   : FindButton(cut, UseAniListCoverText).ClickAsync();
    }

    /// <summary>
    /// Asserts that a change of the cover has succeeded
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="coverId">Identifier of the expected cover, or <see langword="null"/> if there is none</param>
    private static void AssertCoverSaved(IRenderedComponent<SeriesDetailPage> cut, Guid? coverId)
    {
        Assert.Equal(coverId == null
                         ? []
                         : [$"api/covers/{coverId}"],
                     cut.FindAll("img").Select(image => image.GetAttribute("src")));
        Assert.Empty(cut.FindAll("#series-detail-cover"));
        Assert.Empty(cut.FindAll("#series-detail-problem"));
        FindButton(cut, "Change cover");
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
    /// Stores the series with a cover on the server
    /// </summary>
    /// <returns>The identifier of the cover</returns>
    private Guid StoreSeriesWithCover()
    {
        var coverId = Guid.CreateVersion7();

        _collection.Store(_series with
                                  {
                                      CoverImageId = coverId
                                  });

        return coverId;
    }

    /// <summary>
    /// Lets the first request of a change of the cover wait for its answer, which is a success
    /// </summary>
    /// <param name="isUpload">Whether the cover is uploaded instead of taken from AniList</param>
    /// <returns>A <see cref="Task"/> that ends when the server has received the request, and the source that releases the answer</returns>
    private (Task Requested, TaskCompletionSource Answer) DelayCover(bool isUpload)
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request)
        {
            requested.TrySetResult();

            await answer.Task;

            return isUpload
                       ? new HttpResponseMessage(HttpStatusCode.Created)
                       : new HttpResponseMessage(HttpStatusCode.OK)
                         {
                             Content = JsonContent.Create(AddSeriesTestData.CreateMedia())
                         };
        }

        if (isUpload)
        {
            Server.RespondToPrefixAsync(HttpMethod.Put, CoversPath, AnswerAsync);
        }
        else
        {
            Server.RespondAsync(HttpMethod.Get, MediaPath, AnswerAsync);
        }

        return (requested.Task, answer);
    }

    /// <summary>
    /// Asserts that one refusal is kept and that the notice names the series and the reason
    /// </summary>
    /// <param name="reason">Expected reason</param>
    /// <param name="text">Start of the expected text</param>
    private void AssertRefusal(OutboxRefusalReason reason, string text)
    {
        var refusal = Assert.Single(Services.GetRequiredService<CollectionStore>().Refusals);

        Assert.Equal((_series.Id, reason), (refusal.Command?.EntityId, refusal.Reason));

        var entry = Assert.Single(Render<OutboxNotice>().FindAll("li"));

        Assert.Equal($"Cover of {_series.TitleRomaji}", entry.QuerySelector("a")?.TextContent);
        Assert.Contains(text, entry.TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// Asserts that a change of the cover was reported as failed without sending a command, and that it can be tried again
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="expected">Expected text</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertCoverNotSavedAsync(IRenderedComponent<SeriesDetailPage> cut, string expected)
    {
        AssertProblem(cut, expected);
        Assert.Empty(_collection.SentCommands);
        Assert.Single(cut.FindAll("#series-detail-cover"));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));

        await WaitForUnlockAsync(cut);
    }

    /// <summary>
    /// Opens the page of the series and the form of its cover, and waits until commands can be sent
    /// </summary>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<SeriesDetailPage>> RenderCoverFormAsync()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Change cover");

        await WaitForUnlockAsync(cut);

        return cut;
    }

    /// <summary>
    /// Asserts that the only navigation opened the collection
    /// </summary>
    private void AssertCollectionOpened()
    {
        Assert.Equal("series", Assert.Single(Navigation.History).Uri);
    }

    /// <summary>
    /// Gets the only sent command
    /// </summary>
    /// <typeparam name="TCommand">Expected type of the command</typeparam>
    /// <returns>The command</returns>
    private TCommand GetSentCommand<TCommand>()
        where TCommand : SyncCommand
    {
        return Assert.IsType<TCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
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
    /// Lets time pass and waits until the page has reacted to it
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="duration">Duration</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AdvanceAsync(IRenderedComponent<SeriesDetailPage> cut, TimeSpan duration)
    {
        // The page continues on its dispatcher, so everything the elapsed time has triggered precedes the second call.
        await cut.InvokeAsync(() => _timeProvider.Advance(duration));
        await cut.InvokeAsync(() =>
                              {
                              });
    }

    /// <summary>
    /// Lets the time pass for which commands are locked
    /// </summary>
    /// <param name="cut">Rendered page, on which no button is disabled for another reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WaitForUnlockAsync(IRenderedComponent<SeriesDetailPage> cut)
    {
        await AdvanceAsync(cut, _lockDuration);

        Assert.DoesNotContain(cut.FindAll("button"), button => button.HasAttribute("disabled"));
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
    /// Loads the collection, opens the page of the series and waits until commands can be sent
    /// </summary>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<SeriesDetailPage>> RenderPageAsync()
    {
        await PullAsync();

        var cut = Render<SeriesDetailPage>(parameters => parameters.Add(page => page.Id, _series.Id));

        await WaitForUnlockAsync(cut);

        return cut;
    }

    #endregion // Methods
}