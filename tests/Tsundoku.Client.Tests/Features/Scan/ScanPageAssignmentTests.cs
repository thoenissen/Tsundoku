using System.Net;

using AngleSharp.Dom;

using Bunit;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Dashboard;
using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests what the scan page does with scans no volume was found for: recording, listing, dismissing and assigning them
/// </summary>
public sealed class ScanPageAssignmentTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Scanned ISBN no volume has
    /// </summary>
    private const string Isbn = "9783551756367";

    /// <summary>
    /// ISBN of a recorded volume
    /// </summary>
    private const string KnownIsbn = "9783770457007";

    /// <summary>
    /// Another ISBN no volume has
    /// </summary>
    private const string OtherIsbn = "9783753945811";

    /// <summary>
    /// Path of the lookup
    /// </summary>
    private const string LookupPath = $"/api/metadata/isbn/{Isbn}";

    /// <summary>
    /// Start of the path that stores the cover
    /// </summary>
    private const string CoverPath = $"/api/metadata/covers/{Isbn}/";

    /// <summary>
    /// Text of a stored scan
    /// </summary>
    private const string StoredText = "The scan was added to the unresolved scans.";

    /// <summary>
    /// Start of the text of a scan that is only kept in the app
    /// </summary>
    private const string NotSentText = "The scan is stored on this device and is sent as soon as the server can be reached.";

    /// <summary>
    /// Start of the text of an unanswered change
    /// </summary>
    private const string AssignmentWaitingText = "The assignment has not been confirmed yet.";

    /// <summary>
    /// Text of a rejected assignment
    /// </summary>
    private const string RejectedText = "The change could not be saved.";

    /// <summary>
    /// Selector of the reason of a rejected assignment
    /// </summary>
    private const string RejectionSelector = ".isbn-assignment > .form__error";

    /// <summary>
    /// Text of a running assignment
    /// </summary>
    private const string AssigningText = "The ISBN is being assigned…";

    /// <summary>
    /// Text of a successful receipt
    /// </summary>
    private const string ReceivedText = "Marked as received";

    /// <summary>
    /// Text of the button that assigns the ISBN to a volume that is not received
    /// </summary>
    private const string AssignAndReceiveText = "Assign and receive";

    /// <summary>
    /// Text of the button that creates a volume
    /// </summary>
    private const string CreateAndReceiveText = "Create and receive";

    /// <summary>
    /// Text of the button that assigns the ISBN to a volume that is already received
    /// </summary>
    private const string AssignOnlyText = "Assign ISBN";

    /// <summary>
    /// Text that announces that a volume gets the looked-up cover
    /// </summary>
    private const string AddsCoverText = "The volume also gets this cover.";

    /// <summary>
    /// Text that announces that a volume gets the looked-up release date
    /// </summary>
    private const string AddsReleaseDateText = "The volume also gets this release date.";

    /// <summary>
    /// Text that announces that a volume gets the looked-up cover and release date
    /// </summary>
    private const string AddsCoverAndReleaseDateText = "The volume also gets this cover and this release date.";

    /// <summary>
    /// Start of the text of a cover that could not be stored
    /// </summary>
    private const string CoverMissingText = "The cover could not be added.";

    /// <summary>
    /// Selector of the hints about the selected volume
    /// </summary>
    private const string HintSelector = ".isbn-assignment__hint";

    /// <summary>
    /// Text of the button that sends something again
    /// </summary>
    private const string TryAgainText = "Try again";

    /// <summary>
    /// Text of the button that dismisses a scan
    /// </summary>
    private const string DismissText = "Dismiss";

    /// <summary>
    /// Selector of the region with the last result
    /// </summary>
    private const string ResultSelector = ".scan-result[role='status']";

    /// <summary>
    /// Selector of the assignment
    /// </summary>
    private const string AssignmentSelector = ".isbn-assignment";

    /// <summary>
    /// Selector of the entries of the list of unresolved scans
    /// </summary>
    private const string ListSelector = ".unresolved-scans__item";

    /// <summary>
    /// Selector of the entries of the receipts
    /// </summary>
    private const string ReceiptSelector = ".scan-receipts__item";

    /// <summary>
    /// Selector of the list of the editions
    /// </summary>
    private const string EditionSelector = "#isbn-assignment-edition";

    /// <summary>
    /// Selector of the list of the volumes
    /// </summary>
    private const string VolumeSelector = "#isbn-assignment-volume";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Clock, which only moves when a test moves it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Release date of <see cref="_fullMetadata"/>
    /// </summary>
    private readonly DateOnly _lookedUpDate = new(2003, 4, 15);

    /// <summary>
    /// Result of the lookup with a cover and a complete release date
    /// </summary>
    private readonly IsbnMetadataResponse _fullMetadata = CreateMetadata() with
                                                                           {
                                                                               ReleaseDate = new MetadataReleaseDate
                                                                                             {
                                                                                                 Year = 2003,
                                                                                                 Month = 4,
                                                                                                 Day = 15
                                                                                             }
                                                                           };

    /// <summary>
    /// Collection on the stubbed server
    /// </summary>
    private readonly CollectionServerStub _collection;

    /// <summary>
    /// Series of the volumes
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries() with
                                                                     {
                                                                         TitleRomaji = "ONE PIECE"
                                                                     };

    /// <summary>
    /// German edition
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Ordered volume without an ISBN, which is the scanned one and has a cover and a release date
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Ordered volume with an ISBN
    /// </summary>
    private readonly VolumeDto _knownVolume;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanPageAssignmentTests"/> class
    /// </summary>
    public ScanPageAssignmentTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        _collection = new CollectionServerStub(Server);
        _edition = SyncTestData.CreateEdition(_series) with
                                                       {
                                                           Publisher = "Carlsen"
                                                       };
        _volume = SyncTestData.CreateVolume(_edition, 26) with
                                                          {
                                                              Version = 3,
                                                              Label = "Label",
                                                              ListPrice = 7.5m,
                                                              ReleaseDate = new DateOnly(2026, 12, 15),
                                                              CoverImageId = Guid.CreateVersion7(),
                                                              Status = VolumeStatus.Ordered
                                                          };
        _knownVolume = SyncTestData.CreateVolume(_edition, 27, KnownIsbn) with
                                                                          {
                                                                              Status = VolumeStatus.Ordered
                                                                          };

        _collection.Store(_series, _edition, _volume, _knownVolume);

        StubLookup(CreateMetadata());
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store the page reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    /// <summary>
    /// Session of the page
    /// </summary>
    private ScanSession Session => Services.GetRequiredService<ScanSession>();

    /// <summary>
    /// Local state of the scans
    /// </summary>
    private UnresolvedScanTracker Tracker => Services.GetRequiredService<UnresolvedScanTracker>();

    /// <summary>
    /// Names of the types of the commands of every request
    /// </summary>
    private IEnumerable<string> SentTypes => _collection.SentCommands.Select(commands => string.Join(" ", commands.Select(command => command.GetType().Name.Replace("Command", string.Empty, StringComparison.Ordinal))));

    /// <summary>
    /// Number of lookups
    /// </summary>
    private int LookupCount => Server.Requests.Count(request => request.Path == LookupPath);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// An unknown ISBN is recorded at once and looked up, and the page shows both
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownIsbnIsRecordedAndLookedUp()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var command = Assert.IsType<CreateUnresolvedScanCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((Isbn, _timeProvider.GetUtcNow()), (command.Isbn, command.ScannedAt));
        Assert.Contains($"No volume has the ISBN {Isbn}.", GetResult(cut), StringComparison.Ordinal);
        Assert.Contains(StoredText, GetResult(cut), StringComparison.Ordinal);
        Assert.Equal(1, LookupCount);
        Assert.Equal("One piece – Volume 26 – Abenteuer auf der Insel Gottes", cut.Find($"{AssignmentSelector} .media-summary__title").TextContent);
        Assert.Equal(["Carlsen Manga!", "Release: 2003"], cut.FindAll($"{AssignmentSelector} .media-summary__detail").Select(element => element.TextContent));
        Assert.Equal($"api/metadata/covers/{Isbn}", cut.Find($"{AssignmentSelector} img").GetAttribute("src"));
        Assert.Empty(cut.FindAll(ListSelector));
    }

    /// <summary>
    /// A cover that cannot be loaded is replaced by an empty box, like a cover the lookup has not found
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingCoverIsReplaced()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await cut.Find($"{AssignmentSelector} img").TriggerEventAsync("onerror", EventArgs.Empty);

        Assert.Empty(cut.FindAll($"{AssignmentSelector} img"));
        Assert.Single(cut.FindAll($"{AssignmentSelector} .media-summary__cover"));
    }

    /// <summary>
    /// After a single scan without a connection, the page says that the scan is kept and not that it was added, and offers no button to send it:
    /// this happens when the connection returns
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OfflineScanSaysThatItIsKept()
    {
        var cut = await RenderPageAsync();

        await GoOfflineAsync(cut);
        await ScanAsync(cut, Isbn);

        Assert.Contains(NotSentText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(StoredText, GetResult(cut), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll($"{ResultSelector} .form__error"));
        Assert.Equal([DismissText, "Later"], FindButtons(cut, AssignmentSelector).Select(button => button.TextContent));

        RestoreServer();

        await SetConnectionAsync(cut, true);
        await WaitUntilSentAsync(cut);

        Assert.Contains(StoredText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(NotSentText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// The page says that a rejected scan can be lost, and "Try again" sends it with a new command
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedScanSaysThatItCanBeLost()
    {
        var cut = await RenderPageAsync();

        _collection.StubCommands(_ => SyncCommandError.NotFound);

        await ScanAsync(cut, Isbn);

        Assert.Contains("The scan could not be saved. It is lost", GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(StoredText, GetResult(cut), StringComparison.Ordinal);

        RestoreServer();

        await ClickAsync(cut, AssignmentSelector, TryAgainText);
        await WaitForAnswersAsync(cut);

        Assert.Contains(StoredText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(FindButtons(cut, AssignmentSelector), button => button.TextContent == TryAgainText);
        Assert.Empty(Store.Refusals);
    }

    /// <summary>
    /// The scan of an unknown ISBN made offline is still listed after the app was closed, on the page and on the dashboard. It can be dismissed
    /// without a connection, and both commands are sent when the connection returns
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OfflineScanSurvivesRestart()
    {
        using (var closed = CreateDevice())
        {
            Assert.True(await closed.SyncService.PullAsync());

            Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);
            Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

            closed.Session.Receive(Isbn);

            await Polling.UntilAsync(() => closed.Store.GetUnresolvedScans().Any(scan => closed.Store.IsWaiting(scan.Id)));

            using (var device = closed.Restart())
            {
                Assert.False(await device.SyncService.PullAsync());

                var entry = Assert.Single(device.Render<ScanPage>().FindAll(ListSelector));

                Assert.Contains(Isbn, entry.TextContent, StringComparison.Ordinal);
                Assert.Contains(NotSentText, entry.TextContent, StringComparison.Ordinal);
                Assert.Contains(Isbn, device.Render<DashboardPage>().Markup, StringComparison.Ordinal);

                var dismissal = device.Tracker.DismissAsync(Isbn);

                Assert.Empty(device.Store.GetUnresolvedScans());

                RestoreServer();
                device.Connectivity.OnConnectivityChanged(false);
                device.Connectivity.OnConnectivityChanged(true);

                await dismissal;

                Assert.Equal("CreateUnresolvedScan DismissUnresolvedScan", SentTypes.Last());
                Assert.Empty(device.Storage.Records);
            }
        }
    }

    /// <summary>
    /// The open scan is dismissed right after the scan. Without a connection this happens at once as well, and both commands are sent later
    /// </summary>
    /// <param name="isOnline">Whether the device is online</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OpenScanIsDismissed(bool isOnline)
    {
        var cut = await RenderPageAsync();

        if (isOnline == false)
        {
            await GoOfflineAsync(cut);
        }

        await ScanAsync(cut, Isbn);

        // Without a connection, this only ends when the command is answered.
        _ = ClickAsync(cut, AssignmentSelector, DismissText);

        await WaitUntilAsync(cut, () => cut.FindAll(AssignmentSelector).Count == 0);
        await WaitForAnswersAsync(cut);

        Assert.Empty(GetResult(cut));
        Assert.Empty(cut.FindAll(ListSelector));
        Assert.Empty(UnresolvedScanOverview.Create(Store, Tracker));

        if (isOnline == false)
        {
            RestoreServer();

            await SetConnectionAsync(cut, true);
            await WaitUntilSentAsync(cut);
        }

        Assert.Equal(isOnline ? "DismissUnresolvedScan" : "CreateUnresolvedScan DismissUnresolvedScan", SentTypes.Last());
    }

    /// <summary>
    /// An entry of the list is dismissed. If this fails, the entry stays and says so
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ListedScanIsDismissed()
    {
        var scannedOn = new DateOnly(2026, 12, 20);

        _collection.Store(SyncTestData.CreateUnresolvedScan(Isbn, scannedOn.Day));

        var cut = await RenderPageAsync();
        var entry = Assert.Single(cut.FindAll(ListSelector));

        Assert.Equal($"ISBN {Isbn}", entry.QuerySelector(".media-summary__title")?.TextContent);
        Assert.Equal([$"Scanned on {ValueText.FormatDate(scannedOn)}"], entry.QuerySelectorAll(".media-summary__detail").Select(element => element.TextContent));
        Assert.Equal([$"Assign: ISBN {Isbn}", $"{DismissText}: ISBN {Isbn}"], FindButtons(cut, ListSelector).Select(button => button.GetAttribute("aria-label")));

        _collection.StubCommands(_ => SyncCommandError.NotFound);

        await ClickAsync(cut, ListSelector, DismissText);

        Assert.Equal("The scan could not be dismissed.", cut.Find($"{ListSelector} [role='alert']").TextContent);

        RestoreServer();

        await ClickAsync(cut, ListSelector, DismissText);

        Assert.Empty(cut.FindAll(ListSelector));
        Assert.Equal(0, LookupCount);
    }

    /// <summary>
    /// "Later" moves the open scan into the list, and "Assign" opens it again and moves the focus to the assignment
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanIsPostponedAndOpenedAgain()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Empty(JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);

        await ClickAsync(cut, AssignmentSelector, "Later");

        Assert.Empty(GetResult(cut));
        Assert.Empty(cut.FindAll(AssignmentSelector));
        Assert.Single(cut.FindAll(ListSelector));

        await ClickAsync(cut, ListSelector, "Assign");

        Assert.Contains(StoredText, GetResult(cut), StringComparison.Ordinal);
        Assert.Single(cut.FindAll(AssignmentSelector));
        Assert.Empty(cut.FindAll(ListSelector));
        Assert.Single(JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
        Assert.Single(_collection.SentCommands);
    }

    /// <summary>
    /// A scan made offline is sent when the connection returns, and is assigned from the list after another book was scanned. Afterwards
    /// neither the list nor the dashboard contains it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanMadeOfflineIsResolvedLater()
    {
        var cut = await RenderPageAsync();

        await GoOfflineAsync(cut);
        await ScanAsync(cut, Isbn);
        await ScanAsync(cut, OtherIsbn);

        Assert.Contains(NotSentText, Assert.Single(cut.FindAll(ListSelector)).TextContent, StringComparison.Ordinal);

        RestoreServer();

        await SetConnectionAsync(cut, true);
        await WaitUntilSentAsync(cut);

        // That a scan is stored is not mentioned in the list, which only contains a hint if something is wrong.
        Assert.Empty(Assert.Single(cut.FindAll(ListSelector)).QuerySelectorAll(".form__error, .media-summary__detail + .media-summary__detail"));
        Assert.All(UnresolvedScanOverview.Create(Store, Tracker), entry => Assert.Equal(UnresolvedScanState.Stored, entry.State));

        await ClickAsync(cut, ListSelector, "Assign");
        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal((Isbn, VolumeStatus.Received), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.Status));
        Assert.DoesNotContain(Isbn, string.Concat(cut.FindAll(ListSelector).Select(entry => entry.TextContent)), StringComparison.Ordinal);
        Assert.Equal([OtherIsbn], UnresolvedScanOverview.Create(Store, Tracker).Select(entry => entry.Isbn));
        Assert.DoesNotContain(Isbn, Render<DashboardPage>().Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// The proposed volume gets the ISBN and keeps its other values, also those the lookup has found differently, the scan is resolved, and the volume is received with the usual undo
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProposedVolumeIsAssignedAndReceived()
    {
        StubLookup(_fullMetadata);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(_edition.Id.ToString(), GetSelected(cut, EditionSelector));
        Assert.Equal(_volume.Id.ToString(), GetSelected(cut, VolumeSelector));
        Assert.Empty(cut.FindAll(HintSelector));

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);

        var update = Assert.IsType<UpdateVolumeCommand>(_collection.SentCommands[1][0]);

        Assert.Equal((_volume.Id, _volume.Version, Isbn, _volume.Number, _volume.Label, _volume.ListPrice), (update.EntityId, update.BaseVersion, update.Isbn, update.Number, update.Label, update.ListPrice));
        Assert.Equal((_volume.ReleaseDate, _volume.CoverImageId), (Store.FindVolume(_volume.Id)?.ReleaseDate, Store.FindVolume(_volume.Id)?.CoverImageId));
        Assert.Equal((Isbn, VolumeStatus.Received), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.Status));
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(AssignmentSelector));
        Assert.Empty(cut.FindAll(ListSelector));
        Assert.DoesNotContain(Server.Requests, request => request.Method == HttpMethod.Put);

        await ClickAsync(cut, ReceiptSelector, "Undo");

        Assert.Equal((Isbn, VolumeStatus.Ordered), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.Status));
    }

    /// <summary>
    /// A volume that lacks a cover or a release date gets them from the lookup with its ISBN, and the form says so before
    /// </summary>
    /// <param name="hasCover">Whether the volume already has a cover</param>
    /// <param name="hasReleaseDate">Whether the volume already has a release date</param>
    /// <param name="expectedHint">Expected text of the form</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false, false, AddsCoverAndReleaseDateText)]
    [InlineData(false, true, AddsCoverText)]
    [InlineData(true, false, AddsReleaseDateText)]
    public async Task GapsOfVolumeAreFilled(bool hasCover, bool hasReleaseDate, string expectedHint)
    {
        StoreVolumeWithGaps(hasCover, hasReleaseDate);
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(expectedHint, Assert.Single(cut.FindAll(HintSelector)).TextContent);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        string[] expectedCommands = hasCover
                                        ? ["CreateUnresolvedScan", "UpdateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"]
                                        : ["CreateUnresolvedScan", "UpdateVolume", "SetVolumeCover", "MarkVolumeReceived", "ResolveUnresolvedScan"];

        Assert.Equal(expectedCommands, SentTypes);

        var volume = Store.FindVolume(_volume.Id);

        Assert.NotNull(volume);
        Assert.Equal((Isbn, VolumeStatus.Received, hasReleaseDate ? _volume.ReleaseDate : _lookedUpDate), (volume.Isbn, volume.Status, volume.ReleaseDate));
        Assert.DoesNotContain(CoverMissingText, GetResult(cut), StringComparison.Ordinal);

        if (hasCover)
        {
            Assert.Equal(_volume.CoverImageId, volume.CoverImageId);
            Assert.DoesNotContain(Server.Requests, request => request.Method == HttpMethod.Put);
        }
        else
        {
            var command = Assert.IsType<SetVolumeCoverCommand>(Assert.Single(_collection.SentCommands[2]));

            Assert.NotNull(volume.CoverImageId);
            Assert.Equal((_volume.Version + 1, volume.CoverImageId), (command.BaseVersion, command.CoverImageId));
            Assert.Equal($"{CoverPath}{volume.CoverImageId}", Assert.Single(Server.Requests, request => request.Method == HttpMethod.Put).Path);
        }
    }

    /// <summary>
    /// A release date without a day is neither announced nor taken over, because the day must not be invented
    /// </summary>
    /// <param name="month">Month of the release, or <see langword="null"/> if the source only knows the year</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(4)]
    [InlineData(null)]
    public async Task IncompleteReleaseDateIsNotTakenOver(int? month)
    {
        StoreVolumeWithGaps();
        StubLookup(CreateMetadata() with
                                    {
                                        ReleaseDate = new MetadataReleaseDate
                                                      {
                                                          Year = 2003,
                                                          Month = month
                                                      }
                                    });
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(AddsCoverText, Assert.Single(cut.FindAll(HintSelector)).TextContent);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(Isbn, Store.FindVolume(_volume.Id)?.Isbn);
        Assert.Null(Store.FindVolume(_volume.Id)?.ReleaseDate);
        Assert.NotNull(Store.FindVolume(_volume.Id)?.CoverImageId);
    }

    /// <summary>
    /// A cover the browser could not load is not on the screen, so it is neither announced nor taken over
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task HiddenCoverIsNotTakenOver()
    {
        StoreVolumeWithGaps();
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await cut.Find($"{AssignmentSelector} img").TriggerEventAsync("onerror", EventArgs.Empty);

        Assert.Equal(AddsReleaseDateText, Assert.Single(cut.FindAll(HintSelector)).TextContent);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal((Isbn, _lookedUpDate, null), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.ReleaseDate, Store.FindVolume(_volume.Id)?.CoverImageId));
        Assert.DoesNotContain(Server.Requests, request => request.Method == HttpMethod.Put);
        Assert.DoesNotContain(CoverMissingText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// A cover that cannot be stored does not prevent an existing volume from getting the ISBN and the release date, and the result says so
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedCoverStillAssignsIsbn()
    {
        StoreVolumeWithGaps();
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.BadGateway);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);
        Assert.Equal((Isbn, _lookedUpDate, VolumeStatus.Received), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.ReleaseDate, Store.FindVolume(_volume.Id)?.Status));
        Assert.Contains(CoverMissingText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// A volume that does not get the ISBN does not get its cover either
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedAssignmentAddsNoCover()
    {
        StoreVolumeWithGaps();
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        // Like the server, the stub would still execute a command for the cover.
        _collection.StubCommands(command => command is UpdateVolumeCommand ? SyncCommandError.DuplicateIsbn : null);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Single(Server.Requests, request => request.Method == HttpMethod.Put);
        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume"], SentTypes);
        Assert.Equal((null, null, null), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.ReleaseDate, Store.FindVolume(_volume.Id)?.CoverImageId));
    }

    /// <summary>
    /// Values the volume gets while the cover is being stored are kept, and the command is still based on the version the user has seen
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ValuesAddedMeanwhileAreKept()
    {
        var coverResponse = new TaskCompletionSource<HttpResponseMessage>();

        StoreVolumeWithGaps();
        StubLookup(_fullMetadata);
        Server.RespondToPrefixAsync(HttpMethod.Put, CoverPath, _ => coverResponse.Task);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitUntilAsync(cut, () => Server.Requests.Any(request => request.Method == HttpMethod.Put));

        var changed = _volume with
                              {
                                  Version = _volume.Version + 1,
                                  Label = "New label"
                              };

        _collection.Store(changed);

        await PullAsync(cut);

        coverResponse.SetResult(new HttpResponseMessage(HttpStatusCode.Created));

        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);

        var update = Assert.IsType<UpdateVolumeCommand>(_collection.SentCommands[1][0]);

        Assert.Equal((_volume.Version, changed.ReleaseDate, changed.Label), (update.BaseVersion, update.ReleaseDate, update.Label));
        Assert.Equal((Isbn, changed.CoverImageId), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.CoverImageId));
        Assert.DoesNotContain(CoverMissingText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// An assignment that is sent again also adds the cover that was stored before the answer was lost
    /// </summary>
    /// <param name="isStored">Whether the server has stored the commands before the answer was lost</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepeatedAssignmentAddsCover(bool isStored)
    {
        StoreVolumeWithGaps();
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(isStored, true);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume"], SentTypes);

        RestoreServer();

        await RetryAsync(cut);

        Assert.Equal(["UpdateVolume", "SetVolumeCover", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes.Skip(2).SelectMany(types => types.Split(' ')));

        var volume = Store.FindVolume(_volume.Id);

        Assert.Equal((Isbn, _lookedUpDate, VolumeStatus.Received), (volume?.Isbn, volume?.ReleaseDate, volume?.Status));
        Assert.NotNull(volume?.CoverImageId);
        Assert.Equal($"{CoverPath}{volume.CoverImageId}", Assert.Single(Server.Requests, request => request.Method == HttpMethod.Put).Path);
    }

    /// <summary>
    /// A cover the user has chosen counts as the cover of the volume before it is uploaded: the one of the lookup is neither offered nor
    /// assigned, and the result does not say that a cover is missing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WaitingCoverIsNotReplacedByLookup()
    {
        StoreVolumeWithGaps();
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();
        var coverImageId = await ChooseCoverAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(AddsReleaseDateText, Assert.Single(cut.FindAll(HintSelector)).TextContent);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);
        Assert.DoesNotContain(CoverMissingText, GetResult(cut), StringComparison.Ordinal);

        await AssertChosenCoverIsAssignedAsync(cut, coverImageId);
    }

    /// <summary>
    /// A cover the user chooses while the assignment is running is the one the server ends with, although the form has offered the one of the
    /// lookup
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverChosenDuringAssignmentIsKept()
    {
        StoreVolumeWithGaps();
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(AddsCoverAndReleaseDateText, Assert.Single(cut.FindAll(HintSelector)).TextContent);

        var answer = HoldAnswers(_ => null);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitUntilAsync(cut, () => SentTypes.Last() == "UpdateVolume");

        var coverImageId = await ChooseCoverAsync();

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes.SelectMany(types => types.Split(' ')));
        Assert.DoesNotContain(CoverMissingText, GetResult(cut), StringComparison.Ordinal);

        await AssertChosenCoverIsAssignedAsync(cut, coverImageId);
    }

    /// <summary>
    /// A volume that is already received gets the values it lacks as well and keeps its date of receipt
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReceivedVolumeGetsMissingValues()
    {
        _collection.Store(_volume with
                                  {
                                      Status = VolumeStatus.Received,
                                      ReceivedAt = DateTimeOffset.UnixEpoch.AddDays(1),
                                      CoverImageId = null,
                                      ReleaseDate = null
                                  });
        StubLookup(_fullMetadata);
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(AddsCoverAndReleaseDateText, Assert.Single(cut.FindAll(HintSelector)).TextContent);

        await ClickAsync(cut, AssignmentSelector, AssignOnlyText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "SetVolumeCover", "ResolveUnresolvedScan"], SentTypes);

        var volume = Store.FindVolume(_volume.Id);

        Assert.Equal((Isbn, _lookedUpDate, DateTimeOffset.UnixEpoch.AddDays(1)), (volume?.Isbn, volume?.ReleaseDate, volume?.ReceivedAt));
        Assert.NotNull(volume?.CoverImageId);
    }

    /// <summary>
    /// The hint moves the buttons, so they are locked for a moment after a volume with other gaps was chosen. A new volume has no hint
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangedOfferLocksButtons()
    {
        var other = SyncTestData.CreateVolume(_edition, 28);

        _collection.Store(other);

        StubLookup(_fullMetadata);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await UnlockAsync(cut);

        Assert.Empty(cut.FindAll(HintSelector));
        Assert.False(FindButton(cut, AssignmentSelector, AssignAndReceiveText).HasAttribute("disabled"));

        await cut.Find(VolumeSelector).ChangeAsync(other.Id.ToString());

        Assert.Single(cut.FindAll(HintSelector));
        Assert.True(FindButton(cut, AssignmentSelector, AssignAndReceiveText).HasAttribute("disabled"));

        await UnlockAsync(cut);

        Assert.False(FindButton(cut, AssignmentSelector, AssignAndReceiveText).HasAttribute("disabled"));

        await cut.Find(VolumeSelector).ChangeAsync("new");

        Assert.Empty(cut.FindAll(HintSelector));
    }

    /// <summary>
    /// A volume that is already received and lacks nothing only gets the ISBN: it keeps its date of receipt, and there is no receipt to undo
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AssigningReceivedVolumeKeepsReceipt()
    {
        _collection.Store(_volume with
                                  {
                                      Status = VolumeStatus.Received,
                                      ReceivedAt = DateTimeOffset.UnixEpoch.AddDays(1)
                                  });

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await ClickAsync(cut, AssignmentSelector, AssignOnlyText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "ResolveUnresolvedScan"], SentTypes);
        Assert.Equal((Isbn, DateTimeOffset.UnixEpoch.AddDays(1)), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.ReceivedAt));
        Assert.Empty(cut.FindAll(ReceiptSelector));
        Assert.Contains("The ISBN was assigned. The volume was already received.", GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain("Nothing was changed", GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// Two series with the same title are told apart by their type, and nothing can be confirmed before the user has chosen
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AmbiguousSeriesHasToBeChosen()
    {
        var novel = SyncTestData.CreateSeries(2) with
                                                 {
                                                     Type = SeriesType.LightNovel,
                                                     TitleRomaji = "One Piece"
                                                 };

        _collection.Store(novel, SyncTestData.CreateEdition(novel));

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(string.Empty, GetSelected(cut, EditionSelector));
        Assert.Equal(new[] { "Choose an edition", "Manga: ONE PIECE – Edition (Carlsen)", "Light novel: One Piece – Edition" }.Order(StringComparer.Ordinal),
                     cut.FindAll($"{EditionSelector} option").Select(option => option.TextContent).Order(StringComparer.Ordinal));
        Assert.Empty(cut.FindAll(VolumeSelector));

        await UnlockAsync(cut);

        Assert.True(FindButton(cut, AssignmentSelector, AssignAndReceiveText).HasAttribute("disabled"));

        await cut.Find(EditionSelector).ChangeAsync(_edition.Id.ToString());

        Assert.Equal(_volume.Id.ToString(), GetSelected(cut, VolumeSelector));

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(Isbn, Store.FindVolume(_volume.Id)?.Isbn);
    }

    /// <summary>
    /// A volume that is not recorded is created with its ISBN, its cover and its release date, and then received
    /// </summary>
    /// <param name="month">Month of the release, or <see langword="null"/> if the source does not know the day</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(4)]
    [InlineData(null)]
    public async Task MissingVolumeIsCreatedWithCover(int? month)
    {
        RemoveVolume();
        StubLookup(CreateMetadata() with
                                    {
                                        ReleaseDate = new MetadataReleaseDate
                                                      {
                                                          Year = 2003,
                                                          Month = month,
                                                          Day = month == null ? null : 15
                                                      }
                                    });
        Server.RespondToPrefix(HttpMethod.Put, CoverPath, _ => new HttpResponseMessage(HttpStatusCode.Created));

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal("new", GetSelected(cut, VolumeSelector));
        Assert.Equal("26", cut.Find("#isbn-assignment-number").GetAttribute("value"));

        await ClickAsync(cut, AssignmentSelector, CreateAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "CreateVolume SetVolumeCover", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);

        var volume = Store.FindVolumeByIsbn(Isbn);

        Assert.NotNull(volume);
        Assert.Equal((_edition.Id, 26m, VolumeStatus.Received, month == null ? (DateOnly?)null : new DateOnly(2003, 4, 15)), (volume.EditionId, volume.Number, volume.Status, volume.ReleaseDate));
        Assert.Equal($"{CoverPath}{volume.CoverImageId}", Assert.Single(Server.Requests, request => request.Method == HttpMethod.Put).Path);
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(CoverMissingText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// A cover that cannot be stored does not prevent the volume from being created and received, and the result says so
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedCoverStillCreatesVolume()
    {
        RemoveVolume();
        Server.RespondToPrefix(HttpMethod.Put, CoverPath, _ => new HttpResponseMessage(HttpStatusCode.BadGateway));

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await ClickAsync(cut, AssignmentSelector, CreateAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "CreateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);
        Assert.Equal(VolumeStatus.Received, Store.FindVolumeByIsbn(Isbn)?.Status);
        Assert.Contains(CoverMissingText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// A new volume needs a valid number
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NewVolumeNeedsNumber()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await cut.Find(VolumeSelector).ChangeAsync("new");
        await cut.Find("#isbn-assignment-number").InputAsync("abc");
        await UnlockAsync(cut);

        Assert.Single(cut.FindAll($"{AssignmentSelector} [role='alert']"));
        Assert.True(FindButton(cut, AssignmentSelector, CreateAndReceiveText).HasAttribute("disabled"));

        await cut.Find("#isbn-assignment-number").InputAsync("26,5");

        Assert.Empty(cut.FindAll($"{AssignmentSelector} [role='alert']"));

        await ClickAsync(cut, AssignmentSelector, CreateAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(26.5m, Store.FindVolumeByIsbn(Isbn)?.Number);
        Assert.Null(Store.FindVolume(_volume.Id)?.Isbn);
    }

    /// <summary>
    /// If the looked-up volume has another ISBN, it is not offered and the page explains it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeWithOtherIsbnIsExplained()
    {
        StubLookup(CreateMetadata() with
                                    {
                                        VolumeNumber = 27
                                    });

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(string.Empty, GetSelected(cut, VolumeSelector));
        Assert.Contains("Volume 27 already has another ISBN.", cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(_knownVolume.Id.ToString(), cut.Find(VolumeSelector).InnerHtml, StringComparison.Ordinal);
    }

    /// <summary>
    /// Without a result of the lookup the user finds the volume with the search, and the lookup can be repeated
    /// </summary>
    /// <param name="statusCode">Status code of the lookup</param>
    /// <param name="expected">Start of the expected text</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "No source knows this ISBN.")]
    [InlineData(HttpStatusCode.BadGateway, "The lookup failed.")]
    public async Task VolumeIsFoundWithoutLookup(HttpStatusCode statusCode, string expected)
    {
        Server.Respond(HttpMethod.Get, LookupPath, statusCode);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Contains(expected, cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);
        Assert.Single(cut.FindAll($"{EditionSelector} option"));

        await cut.Find("#isbn-assignment-search").InputAsync("naruto");

        Assert.Contains("No matching series", cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);

        await cut.Find("#isbn-assignment-search").InputAsync("piece");
        await cut.Find(EditionSelector).ChangeAsync(_edition.Id.ToString());
        await cut.Find(VolumeSelector).ChangeAsync(_volume.Id.ToString());
        await ClickAsync(cut, AssignmentSelector, "Look up again");

        Assert.Equal(2, LookupCount);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Equal(Isbn, Store.FindVolume(_volume.Id)?.Isbn);
    }

    /// <summary>
    /// A rejected assignment neither receives the volume nor resolves the scan, and its reason is shown above the form
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedAssignmentKeepsScan()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        _collection.StubCommands(command => command is UpdateVolumeCommand ? SyncCommandError.Deleted : SyncCommandError.IsbnMismatch);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        // No resolution is sent, because the scan is only resolved after the receipt.
        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume"], SentTypes);
        Assert.Empty(Store.Refusals);
        Assert.Equal((null, VolumeStatus.Ordered), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.Status));
        Assert.Equal(RejectedText, cut.Find(RejectionSelector).TextContent);
        Assert.DoesNotContain(RejectedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Single(cut.FindAll(EditionSelector));
        Assert.Single(Store.GetUnresolvedScans());

        // The form was hidden in the meantime, so the focus brings the reason into view.
        JSInterop.VerifyFocusAsyncInvoke();

        // The reason is also part of the list, for example after another book was scanned.
        await ClickAsync(cut, AssignmentSelector, "Later");

        Assert.Contains(RejectedText, Assert.Single(cut.FindAll(ListSelector)).TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// The search is not part of the form, because Enter in it would confirm a selection that still matches the search
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SearchDoesNotSubmitForm()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var search = cut.Find("#isbn-assignment-search");

        Assert.Null(search.Closest("form"));
        Assert.False(search.HasAttribute("form"));
        Assert.NotNull(cut.Find(EditionSelector).Closest("form"));
    }

    /// <summary>
    /// A recorded series without an edition cannot be chosen, and the hint says that the edition is missing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesWithoutEditionIsExplained()
    {
        _collection.Store(_edition with
                                   {
                                       IsDeleted = true
                                   },
                          _volume with
                                  {
                                      IsDeleted = true
                                  },
                          _knownVolume with
                                       {
                                           IsDeleted = true
                                       });

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Single(Store.GetSeries());
        Assert.Contains("No matching series with an edition is part of the collection.", cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// If somebody else has assigned the ISBN in the meantime, the page shows this volume and offers to receive it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DuplicateIsbnShowsOwner()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var owner = SyncTestData.CreateVolume(_edition, 30, Isbn);

        _collection.Store(owner);
        _collection.StubCommands(command => command is UpdateVolumeCommand ? SyncCommandError.DuplicateIsbn : SyncCommandError.IsbnMismatch);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Contains("Another volume already has this ISBN.", GetResult(cut), StringComparison.Ordinal);
        Assert.Contains($"A volume has the ISBN {Isbn} by now.", GetResult(cut), StringComparison.Ordinal);
        Assert.Contains("ONE PIECE – Volume 30", cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);

        RestoreServer();

        await ClickAsync(cut, AssignmentSelector, "Receive");
        await WaitForAnswersAsync(cut);

        Assert.Equal(["MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes.Skip(2));
        Assert.Equal(VolumeStatus.Received, Store.FindVolume(owner.Id)?.Status);
        Assert.Empty(Store.GetUnresolvedScans());
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// If the volume with the ISBN is already received, the scan is removed from the list without changing the volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanOfReceivedVolumeIsRemoved()
    {
        _collection.Store(SyncTestData.CreateUnresolvedScan(Isbn),
                          _volume with
                                  {
                                      Isbn = Isbn,
                                      Status = VolumeStatus.Received
                                  });

        var cut = await RenderPageAsync();

        await ClickAsync(cut, ListSelector, "Assign");

        Assert.Equal($"A volume has the ISBN {Isbn} by now.", GetResult(cut));

        await ClickAsync(cut, AssignmentSelector, "Remove from the list");
        await WaitForAnswersAsync(cut);

        Assert.Equal(["ResolveUnresolvedScan"], SentTypes);
        Assert.Empty(GetResult(cut));
        Assert.Empty(cut.FindAll(ListSelector));
        Assert.Equal(0, LookupCount);
    }

    /// <summary>
    /// If the server rejects the removal of the scan from the list, its entry stays and says so
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedRemovalIsReported()
    {
        _collection.Store(SyncTestData.CreateUnresolvedScan(Isbn),
                          _volume with
                                  {
                                      Isbn = Isbn,
                                      Status = VolumeStatus.Received
                                  });

        var cut = await RenderPageAsync();

        await ClickAsync(cut, ListSelector, "Assign");

        _collection.StubCommands(_ => SyncCommandError.IsbnMismatch);

        await ClickAsync(cut, AssignmentSelector, "Remove from the list");

        cut.WaitForAssertion(() => Assert.Equal("The scan could not be removed from the list.", cut.Find($"{ListSelector} [role='alert']").TextContent));
    }

    /// <summary>
    /// An unanswered assignment is sent again with the same commands and without an action of the user, also after another book was scanned and
    /// the page was left. Until then the page says that it is waiting and offers no button for it
    /// </summary>
    /// <param name="isStored">Whether the server has stored the commands before the answer was lost</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnansweredAssignmentIsRepeated(bool isStored)
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(isStored, true);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        Assert.Contains(AssignmentWaitingText, GetResult(cut), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(EditionSelector));
        Assert.Equal(["Later"], FindButtons(cut, AssignmentSelector).Select(button => button.TextContent));

        await ScanAsync(cut, KnownIsbn);
        await DisposeComponentsAsync();

        cut = Render<ScanPage>();

        Assert.Contains(AssignmentWaitingText, Assert.Single(cut.FindAll(ListSelector)).TextContent, StringComparison.Ordinal);
        Assert.Empty(FindButtons(cut, ListSelector));

        RestoreServer();

        await RetryAsync(cut);

        var assignments = _collection.SentCommands.SelectMany(commands => commands).OfType<UpdateVolumeCommand>().ToList();

        Assert.Equal(3, assignments.Count);
        Assert.Single(assignments.Distinct());
        Assert.Equal((Isbn, VolumeStatus.Received), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.Status));
        Assert.Empty(cut.FindAll(ListSelector));
        Assert.Equal(2, cut.FindAll(ReceiptSelector).Count);
    }

    /// <summary>
    /// If the answer to an assignment arrives an hour later, the volume is received without an action of the user and with the time at which the
    /// user confirmed the assignment. The scan is resolved after the receipt
    /// </summary>
    /// <param name="isNewVolume">Whether the assignment creates the volume</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WaitingAssignmentIsReceivedWithTimeOfConfirmation(bool isNewVolume)
    {
        if (isNewVolume)
        {
            RemoveVolume();
        }

        _collection.Time = DateTimeOffset.MaxValue;

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(false, true);

        // The lock ends a second after the scan, and the button is clicked right then.
        var confirmedAt = _timeProvider.GetUtcNow().AddSeconds(1);

        await ClickAsync(cut, AssignmentSelector, isNewVolume ? CreateAndReceiveText : AssignAndReceiveText);
        await WaitForAnswersAsync(cut);
        await SetConnectionAsync(cut, false);

        _timeProvider.Advance(TimeSpan.FromHours(1));

        RestoreServer();

        await SetConnectionAsync(cut, true);
        await WaitUntilSentAsync(cut);

        Assert.Equal((VolumeStatus.Received, confirmedAt), (Store.FindVolumeByIsbn(Isbn)?.Status, Store.FindVolumeByIsbn(Isbn)?.ReceivedAt));
        Assert.Equal(["MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes.SelectMany(types => types.Split(' ')).TakeLast(2));
        Assert.Empty(Store.GetUnresolvedScans());
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// If the app is closed while an assignment is waiting, the assignment is sent after the restart. The scan stays open, and receiving the
    /// volume from the list sends the receipt and then the resolution
    /// </summary>
    /// <param name="isNewVolume">Whether the assignment creates the volume</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestartDuringAssignmentKeepsScan(bool isNewVolume)
    {
        using (var closed = CreateDevice())
        {
            Assert.True(await closed.SyncService.PullAsync());

            closed.Session.Receive(Isbn);

            await Polling.UntilAsync(() => closed.Store.WaitingCount == 0);

            Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

            var assigner = closed.Services.GetRequiredService<VolumeAssigner>();

            _ = isNewVolume
                    ? assigner.CreateAsync(Isbn, _edition.Id, 30, null)
                    : assigner.AssignAsync(Isbn, _volume, false, null);

            await Polling.UntilAsync(() => closed.Tracker.Find(Isbn)?.Assignment?.IsWaiting == true);

            using (var device = closed.Restart())
            {
                RestoreServer();

                Assert.True(await device.SyncService.PullAsync());

                Assert.Equal(0, device.Store.WaitingCount);
                Assert.Equal(isNewVolume ? "CreateVolume" : "UpdateVolume", SentTypes.Last());
                Assert.Single(device.Store.GetUnresolvedScans());
                Assert.NotEqual(VolumeStatus.Received, device.Store.FindVolumeByIsbn(Isbn)?.Status);

                var cut = device.Render<ScanPage>();

                Assert.Contains(Isbn, Assert.Single(cut.FindAll(ListSelector)).TextContent, StringComparison.Ordinal);

                await ClickAsync(cut, ListSelector, "Assign");
                await ClickAsync(cut, AssignmentSelector, "Receive");
                await Polling.UntilAsync(() => device.Store.WaitingCount == 0);

                Assert.Equal(["MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes.SelectMany(types => types.Split(' ')).TakeLast(2));
                Assert.Equal(VolumeStatus.Received, device.Store.FindVolumeByIsbn(Isbn)?.Status);
                Assert.Empty(device.Store.GetUnresolvedScans());
            }
        }
    }

    /// <summary>
    /// The page shows the reason of a rejected scan, assignment, dismissal or resolution only in the mode Receive. In the mode Check the notice
    /// reports it, also after a restart
    /// </summary>
    /// <param name="change">Rejected change</param>
    /// <param name="isCheck">Whether the user switches to the mode Check before the answer</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("Scan", true)]
    [InlineData("Scan", false)]
    [InlineData("Assignment", true)]
    [InlineData("Assignment", false)]
    [InlineData("Dismissal", true)]
    [InlineData("Dismissal", false)]
    [InlineData("Resolution", true)]
    [InlineData("Resolution", false)]
    public async Task RejectionInCheckModeIsReported(string change, bool isCheck)
    {
        if (change != "Scan")
        {
            _collection.Store(SyncTestData.CreateUnresolvedScan(Isbn));
        }

        using (var device = CreateDevice())
        {
            Assert.True(await device.SyncService.PullAsync());

            var cut = device.Render<ScanPage>();
            var answer = HoldAnswers(_ => SyncCommandError.IsbnMismatch);
            var running = change switch
                          {
                              "Scan" => Task.Run(() => device.Tracker.Record(Isbn), Xunit.TestContext.Current.CancellationToken),
                              "Assignment" => device.Services.GetRequiredService<VolumeAssigner>().AssignAsync(Isbn, _volume, false, null),
                              "Dismissal" => device.Tracker.DismissAsync(Isbn),
                              _ => device.Tracker.ResolveAsync(Isbn, _volume.Id)
                          };

            if (isCheck)
            {
                device.Session.SwitchMode(ScanMode.Check);
            }

            answer.SetResult();

            await running;
            await Polling.UntilAsync(() => device.Store.WaitingCount == 0 && device.Tracker.Entries.Any(entry => entry.Assignment == null));

            Assert.Equal(isCheck ? 1 : 0, device.Store.Refusals.Count);

            if (isCheck == false)
            {
                cut.WaitForAssertion(() => Assert.Single(cut.Find(ListSelector).QuerySelectorAll(".form__error")));
            }

            using (var restarted = device.Restart())
            {
                await restarted.SyncService.PullAsync();

                Assert.Equal(isCheck ? 1 : 0, restarted.Store.Refusals.Count);
            }
        }
    }

    /// <summary>
    /// As long as an assignment is unanswered, a pull that shows a volume with the ISBN changes nothing, and scanning the book again does not
    /// either: only the answer tells whether the book still has to be received
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredAssignmentPrecedesCollection()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(true, true);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitForAnswersAsync(cut);

        // The commands still fail.
        _collection.StubChanges();

        await PullAsync(cut);

        Assert.Equal(Isbn, Store.FindVolume(_volume.Id)?.Isbn);

        var waitingCount = Store.WaitingCount;

        await ScanAsync(cut, Isbn);

        Assert.Equal(waitingCount, Store.WaitingCount);
        Assert.Contains(AssignmentWaitingText, GetResult(cut), StringComparison.Ordinal);
        Assert.Equal(["Later"], FindButtons(cut, AssignmentSelector).Select(button => button.TextContent));
        Assert.Empty(cut.FindAll(ReceiptSelector));

        RestoreServer();

        await RetryAsync(cut);

        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Empty(UnresolvedScanOverview.Create(Store, Tracker));
    }

    /// <summary>
    /// A rescan while the assignment is running only shows its state: the collection already shows the volume with the ISBN, but the
    /// server can still reject the assignment
    /// </summary>
    /// <param name="isRejected">Whether the server rejects the assignment</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RescanDuringAssignmentChangesNothing(bool isRejected)
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var answer = HoldAnswers(_ => isRejected ? SyncCommandError.Deleted : null);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await RaiseScanAsync(cut, Isbn);

        Assert.Equal(Isbn, Store.FindVolume(_volume.Id)?.Isbn);
        Assert.Contains(AssigningText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain("No volume has the ISBN", GetResult(cut), StringComparison.Ordinal);
        Assert.Equal(["Later"], FindButtons(cut, AssignmentSelector).Select(button => button.TextContent));
        Assert.Equal(2, _collection.SentCommands.Count);

        _collection.StubCommands(_ => null);
        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Equal(isRejected ? VolumeStatus.Ordered : VolumeStatus.Received, Store.FindVolume(_volume.Id)?.Status);
        Assert.Equal(isRejected ? 2 : 4, _collection.SentCommands.Count);
        Assert.Contains(isRejected ? RejectedText : ReceivedText, isRejected ? cut.Find(RejectionSelector).TextContent : GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// The assignment is running until the command for the cover is answered, so a rescan during it changes nothing. The volume is then received
    /// with every outcome, and the result says if the cover is missing. An unanswered command does not hold up the receipt, which is sent after it
    /// </summary>
    /// <param name="isStored">Whether the server stores the cover of the volume</param>
    /// <param name="isAnswered">Whether the answer arrives; an answer without a stored cover rejects the command</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task RescanDuringCoverChangesNothing(bool isStored, bool isAnswered)
    {
        StoreVolumeWithGaps();
        StubCover(HttpStatusCode.Created);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var answer = HoldCoverAnswer(isStored, isAnswered);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await WaitUntilAsync(cut, () => SentTypes.Last() == "SetVolumeCover");
        await RaiseScanAsync(cut, Isbn);

        string[] expectedCommands = ["CreateUnresolvedScan", "UpdateVolume", "SetVolumeCover"];

        Assert.Equal(expectedCommands, SentTypes);
        Assert.Equal((Isbn, VolumeStatus.Ordered), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.Status));
        Assert.Contains(AssigningText, GetResult(cut), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(ReceiptSelector));

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        if (isAnswered == false)
        {
            Assert.Equal(VolumeStatus.Received, Store.FindVolume(_volume.Id)?.Status);

            RestoreServer();

            await RetryAsync(cut);

            Assert.Equal("SetVolumeCover MarkVolumeReceived ResolveUnresolvedScan", SentTypes.Last());
        }
        else
        {
            Assert.Equal([.. expectedCommands, "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);
        }

        Assert.Equal((Isbn, VolumeStatus.Received), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.Status));
        Assert.Equal(isStored || isAnswered == false, Store.FindVolume(_volume.Id)?.CoverImageId != null);
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Equal(isStored == false && isAnswered, GetResult(cut).Contains(CoverMissingText, StringComparison.Ordinal));
        Assert.Single(cut.FindAll(ReceiptSelector));
    }

    /// <summary>
    /// A book scanned while an assignment is running keeps its result, and the assigned volume is received as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NextScanKeepsItsResult()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var answer = HoldAnswers(_ => null);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);
        await RaiseScanAsync(cut, KnownIsbn);

        Assert.Contains(AssigningText, Assert.Single(cut.FindAll(ListSelector)).TextContent, StringComparison.Ordinal);

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Contains("Volume 27", GetResult(cut), StringComparison.Ordinal);
        Assert.Equal(2, cut.FindAll(ReceiptSelector).Count);
        Assert.Empty(cut.FindAll(ListSelector));
    }

    /// <summary>
    /// An assignment confirmed while the scan is still being sent is sent after it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AssignmentFollowsScan()
    {
        var cut = await RenderPageAsync();
        var answer = HoldAnswers(_ => null);

        await RaiseScanAsync(cut, Isbn);

        Assert.Contains("Saving the scan…", GetResult(cut), StringComparison.Ordinal);

        await ClickAsync(cut, AssignmentSelector, AssignAndReceiveText);

        Assert.Single(_collection.SentCommands);

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Equal(["CreateUnresolvedScan", "UpdateVolume", "MarkVolumeReceived", "ResolveUnresolvedScan"], SentTypes);
        Assert.Empty(Store.GetUnresolvedScans());
    }

    /// <summary>
    /// Offline nothing is looked up, and the lookup starts when the connection returns. If the connection is lost afterwards, the button
    /// that assigns is disabled
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OfflineDisablesAssigning()
    {
        const string onlineOnlyText = "You are offline.";

        var cut = await RenderPageAsync();

        await GoOfflineAsync(cut);
        await ScanAsync(cut, Isbn);

        Assert.Contains(onlineOnlyText, cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);
        Assert.Equal(0, LookupCount);

        RestoreServer();

        await SetConnectionAsync(cut, true);
        await WaitForAnswersAsync(cut);

        Assert.DoesNotContain(onlineOnlyText, cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);
        Assert.Equal(1, LookupCount);

        await UnlockAsync(cut);

        Assert.False(FindButton(cut, AssignmentSelector, AssignAndReceiveText).HasAttribute("disabled"));

        await GoOfflineAsync(cut);
        await UnlockAsync(cut);

        Assert.Contains(onlineOnlyText, cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);
        Assert.True(FindButton(cut, AssignmentSelector, AssignAndReceiveText).HasAttribute("disabled"));
        Assert.False(FindButton(cut, AssignmentSelector, DismissText).HasAttribute("disabled"));
    }

    /// <summary>
    /// Scanning a book whose volume has the ISBN by now resolves its open scan, whether the scan receives the volume or not
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <param name="expectedCommands">Expected commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.Ordered, new[] { "MarkVolumeReceived", "ResolveUnresolvedScan" })]
    [InlineData(VolumeStatus.Received, new[] { "ResolveUnresolvedScan" })]
    public async Task ScanOfKnownIsbnResolvesOpenScan(VolumeStatus status, string[] expectedCommands)
    {
        _collection.Store(SyncTestData.CreateUnresolvedScan(KnownIsbn),
                          _knownVolume with
                                       {
                                           Status = status
                                       });

        var cut = await RenderPageAsync();

        await ScanAsync(cut, KnownIsbn);
        await WaitForAnswersAsync(cut);

        Assert.Equal(expectedCommands, SentTypes);
        Assert.Empty(Store.GetUnresolvedScans());
        Assert.Empty(cut.FindAll(ListSelector));
        Assert.Equal(status == VolumeStatus.Ordered ? 1 : 0, FindButtons(cut, ReceiptSelector).Count);
    }

    /// <summary>
    /// The address of an entry opens it once, also if the collection is loaded later or the mode Check was used before
    /// </summary>
    /// <param name="isLoadedBefore">Whether the collection is loaded before the page is shown</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddressOpensScan(bool isLoadedBefore)
    {
        _collection.Store(SyncTestData.CreateUnresolvedScan(Isbn), SyncTestData.CreateUnresolvedScan(OtherIsbn));

        Session.SwitchMode(ScanMode.Check);

        if (isLoadedBefore)
        {
            await Services.GetRequiredService<SyncService>().PullAsync();
        }

        Navigation.NavigateTo($"scan?isbn={Isbn}");

        var cut = Render<ScanPage>();

        if (isLoadedBefore == false)
        {
            await PullAsync(cut);
        }

        Assert.Equal(ScanMode.Receive, Session.Mode);
        Assert.Contains(Isbn, GetResult(cut), StringComparison.Ordinal);
        Assert.Single(cut.FindAll(AssignmentSelector));
        Assert.Contains(OtherIsbn, Assert.Single(cut.FindAll(ListSelector)).TextContent, StringComparison.Ordinal);
        Assert.Equal("http://localhost/scan", Navigation.Uri);

        await ClickAsync(cut, AssignmentSelector, "Later");
        await PullAsync(cut);

        Assert.Empty(cut.FindAll(AssignmentSelector));
    }

    /// <summary>
    /// The address of an ISBN without an open scan shows the page as usual
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddressWithoutScanIsIgnored()
    {
        Navigation.NavigateTo($"scan?isbn={Isbn}");

        var cut = await RenderPageAsync();

        Assert.Empty(GetResult(cut));
        Assert.Empty(cut.FindAll(AssignmentSelector));
        Assert.Equal("http://localhost/scan", Navigation.Uri);
    }

    /// <summary>
    /// The mode Check neither records an unknown ISBN nor lists the unresolved scans
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CheckKeepsScansOut()
    {
        _collection.Store(SyncTestData.CreateUnresolvedScan(OtherIsbn));

        Session.SwitchMode(ScanMode.Check);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Empty(_collection.SentCommands);
        Assert.Empty(cut.FindAll(ListSelector));
        Assert.Empty(cut.FindAll(AssignmentSelector));
        Assert.Equal(0, LookupCount);
    }

    /// <summary>
    /// The buttons are locked after the result of the lookup has moved them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ResultOfLookupLocksButtons()
    {
        var lookup = new TaskCompletionSource();

        Server.RespondAsync(HttpMethod.Get,
                            LookupPath,
                            async _ =>
                            {
                                await lookup.Task;

                                return new HttpResponseMessage(HttpStatusCode.NotFound);
                            });

        var cut = await RenderPageAsync();

        await RaiseScanAsync(cut, Isbn);

        Assert.Contains("Looking up the ISBN…", cut.Find(AssignmentSelector).TextContent, StringComparison.Ordinal);

        await UnlockAsync(cut);

        Assert.False(FindButton(cut, AssignmentSelector, DismissText).HasAttribute("disabled"));

        lookup.SetResult();

        await WaitUntilAsync(cut, () => cut.FindAll(EditionSelector).Count > 0);

        Assert.True(FindButton(cut, AssignmentSelector, DismissText).HasAttribute("disabled"));
    }

    /// <summary>
    /// Creates the result of the DNB for the scanned ISBN
    /// </summary>
    /// <returns>The result with the cover of another source</returns>
    private static IsbnMetadataResponse CreateMetadata()
    {
        return new IsbnMetadataResponse
               {
                   Isbn = Isbn,
                   Source = MetadataSource.Dnb,
                   Title = "Abenteuer auf der Insel Gottes",
                   SeriesTitle = "One piece",
                   VolumeNumber = 26,
                   Publisher = "Carlsen Manga!",
                   ReleaseDate = new MetadataReleaseDate
                                 {
                                     Year = 2003
                                 },
                   CoverImageUrl = "https://example.com/cover.jpg",
                   FallbackCoverImageUrl = null
               };
    }

    /// <summary>
    /// Gets the text of the region with the last result
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The text</returns>
    private static string GetResult(IRenderedComponent<ScanPage> cut)
    {
        return cut.Find(ResultSelector).TextContent.Trim();
    }

    /// <summary>
    /// Gets the value selected in a list
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="selector">Selector of the list</param>
    /// <returns>The value</returns>
    private static string? GetSelected(IRenderedComponent<ScanPage> cut, string selector)
    {
        return cut.Find(selector).GetAttribute("value") ?? string.Empty;
    }

    /// <summary>
    /// Finds the buttons of a part of the page
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="selector">Selector of the part</param>
    /// <returns>The buttons</returns>
    private static IReadOnlyList<IElement> FindButtons(IRenderedComponent<ScanPage> cut, string selector)
    {
        return cut.FindAll($"{selector} button").ToList();
    }

    /// <summary>
    /// Finds a button of a part of the page
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="selector">Selector of the part</param>
    /// <param name="text">Text of the button</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IRenderedComponent<ScanPage> cut, string selector, string text)
    {
        return Assert.Single(FindButtons(cut, selector), button => button.TextContent.Trim() == text);
    }

    /// <summary>
    /// Raises the event of the scanner without waiting for the server
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="isbn">ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static Task RaiseScanAsync(IRenderedComponent<ScanPage> cut, string isbn)
    {
        return cut.InvokeAsync(() => cut.FindComponent<BarcodeScanner>().Instance.OnIsbnScanned.InvokeAsync(isbn));
    }

    /// <summary>
    /// Waits until a condition is met on the dispatcher of the renderer, so that it never sees a half processed answer
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="condition">Condition</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task WaitUntilAsync(IRenderedComponent<ScanPage> cut, Func<bool> condition)
    {
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(Xunit.TestContext.Current.CancellationToken))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(30));

            while (await cut.InvokeAsync(condition) == false)
            {
                await Task.Delay(1, timeout.Token);
            }
        }
    }

    /// <summary>
    /// Loads the collection and renders the page
    /// </summary>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<ScanPage>> RenderPageAsync()
    {
        await Services.GetRequiredService<SyncService>().PullAsync();

        return Render<ScanPage>();
    }

    /// <summary>
    /// Scans an ISBN and waits until the first attempt of every change has ended
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="isbn">ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ScanAsync(IRenderedComponent<ScanPage> cut, string isbn)
    {
        await RaiseScanAsync(cut, isbn);

        await WaitForAnswersAsync(cut);
    }

    /// <summary>
    /// Waits until the first attempt of every change has ended and the page has processed the answers
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task WaitForAnswersAsync(IRenderedComponent<ScanPage> cut)
    {
        return WaitUntilAsync(cut,
                              () => Session.Receipts.All(receipt => receipt.IsRunning == false || receipt.IsWaiting)
                                    && Tracker.Entries.All(entry => entry.Assignment?.IsWaiting != false)
                                    && Store.GetSendable().All(entry => entry.IsWaiting)
                                    && cut.FindAll(".isbn-assignment__loading").Count == 0);
    }

    /// <summary>
    /// Waits until the server has answered every change and the page has processed the answers
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WaitUntilSentAsync(IRenderedComponent<ScanPage> cut)
    {
        await WaitUntilAsync(cut, () => Store.WaitingCount == 0);
        await WaitForAnswersAsync(cut);
    }

    /// <summary>
    /// Lets the time pass after which waiting changes are sent again, and waits for the answers
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RetryAsync(IRenderedComponent<ScanPage> cut)
    {
        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        await WaitUntilSentAsync(cut);
    }

    /// <summary>
    /// Chooses a cover for the volume without an ISBN while uploads fail
    /// </summary>
    /// <returns>The identifier of the cover</returns>
    private async Task<Guid> ChooseCoverAsync()
    {
        var cover = new CoverUpload
                    {
                        Id = Guid.CreateVersion7(),
                        ContentType = "image/png",
                        Data = [1, 2, 3]
                    };

        Server.Respond(HttpMethod.Put, $"/api/covers/{cover.Id}", HttpStatusCode.ServiceUnavailable);

        await Services.GetRequiredService<CommandDispatcher>().DispatchAsync([VolumeCommands.SetCover(_volume, cover.Id)], cover);

        Assert.True(Store.HasWaitingCover(_volume.Id));

        return cover.Id;
    }

    /// <summary>
    /// Lets the upload of the chosen cover succeed and checks that the volume ends with it
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="coverImageId">Identifier of the cover</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertChosenCoverIsAssignedAsync(IRenderedComponent<ScanPage> cut, Guid coverImageId)
    {
        Server.Respond(HttpMethod.Put, $"/api/covers/{coverImageId}", HttpStatusCode.Created);

        await RetryAsync(cut);
        await PullAsync(cut);

        Assert.Equal((Isbn, coverImageId), (Store.FindVolume(_volume.Id)?.Isbn, Store.FindVolume(_volume.Id)?.CoverImageId));
        Assert.Equal(coverImageId, Assert.Single(_collection.SentCommands.SelectMany(commands => commands).OfType<SetVolumeCoverCommand>()).CoverImageId);
    }

    /// <summary>
    /// Creates an app that can be closed and started again
    /// </summary>
    /// <returns>The app</returns>
    private ClientInstance CreateDevice()
    {
        return new ClientInstance(Server, _timeProvider, new DeviceStorage());
    }

    /// <summary>
    /// Ends the lock of the buttons
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UnlockAsync(IRenderedComponent<ScanPage> cut)
    {
        var renderCount = cut.RenderCount;

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        await WaitUntilAsync(cut, () => cut.RenderCount > renderCount);
    }

    /// <summary>
    /// Ends the lock and clicks a button
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="selector">Selector of the part of the page with the button</param>
    /// <param name="text">Text of the button</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ClickAsync(IRenderedComponent<ScanPage> cut, string selector, string text)
    {
        await UnlockAsync(cut);

        var button = FindButton(cut, selector, text);

        Assert.False(button.HasAttribute("disabled"));

        if (button.GetAttribute("type") == "submit")
        {
            // The assignment is running until the answer arrives, which a test can hold back.
            _ = cut.Find($"{selector} form").SubmitAsync();
        }
        else
        {
            await button.ClickAsync();
        }
    }

    /// <summary>
    /// Requests the changes of the server and waits until the page shows them
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task PullAsync(IRenderedComponent<ScanPage> cut)
    {
        await cut.InvokeAsync(() => Services.GetRequiredService<SyncService>().PullAsync());
    }

    /// <summary>
    /// Reports the connection of the device
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="isOnline">Whether the device is online</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task SetConnectionAsync(IRenderedComponent<ScanPage> cut, bool isOnline)
    {
        return cut.InvokeAsync(() => Services.GetRequiredService<ConnectivityService>().OnConnectivityChanged(isOnline));
    }

    /// <summary>
    /// Disconnects the device, so that all commands and pulls fail
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task GoOfflineAsync(IRenderedComponent<ScanPage> cut)
    {
        LoseAnswer(false, true);

        await SetConnectionAsync(cut, false);
    }

    /// <summary>
    /// Deletes the volume without an ISBN on the server
    /// </summary>
    private void RemoveVolume()
    {
        _collection.Store(_volume with
                                  {
                                      IsDeleted = true
                                  });
    }

    /// <summary>
    /// Removes values of the volume without an ISBN on the server
    /// </summary>
    /// <param name="hasCover">Whether the volume keeps its cover</param>
    /// <param name="hasReleaseDate">Whether the volume keeps its release date</param>
    private void StoreVolumeWithGaps(bool hasCover = false, bool hasReleaseDate = false)
    {
        _collection.Store(_volume with
                                  {
                                      CoverImageId = hasCover ? _volume.CoverImageId : null,
                                      ReleaseDate = hasReleaseDate ? _volume.ReleaseDate : null
                                  });
    }

    /// <summary>
    /// Answers the requests that store the cover of the lookup
    /// </summary>
    /// <param name="statusCode">Status code of the answers</param>
    private void StubCover(HttpStatusCode statusCode)
    {
        Server.RespondToPrefix(HttpMethod.Put, CoverPath, _ => new HttpResponseMessage(statusCode));
    }

    /// <summary>
    /// Lets the lookup of the scanned ISBN return a result
    /// </summary>
    /// <param name="metadata">Result</param>
    private void StubLookup(IsbnMetadataResponse metadata)
    {
        Server.Respond(HttpMethod.Get, LookupPath, HttpStatusCode.OK, metadata);
    }

    /// <summary>
    /// Holds back the answers to commands
    /// </summary>
    /// <param name="reject">Returns the reason of rejecting a command, or <see langword="null"/> to apply it</param>
    /// <returns>Releases all answers</returns>
    private TaskCompletionSource HoldAnswers(Func<SyncCommand, SyncCommandError?> reject)
    {
        var answer = new TaskCompletionSource();

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                var commands = _collection.SentCommands[^1];

                                await answer.Task;

                                return _collection.CreateResponse(commands, reject);
                            });

        return answer;
    }

    /// <summary>
    /// Holds back the answer to the command for the cover of a volume; all other commands are applied at once
    /// </summary>
    /// <param name="isStored">Whether the server stores the cover of the volume</param>
    /// <param name="isAnswered">Whether the answer arrives; an answer without a stored cover rejects the command</param>
    /// <returns>Releases the answer</returns>
    private TaskCompletionSource HoldCoverAnswer(bool isStored, bool isAnswered)
    {
        var answer = new TaskCompletionSource();

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                var commands = _collection.SentCommands[^1];

                                if (commands[0] is SetVolumeCoverCommand)
                                {
                                    await answer.Task;
                                }

                                var response = _collection.CreateResponse(commands, command => command is SetVolumeCoverCommand && isStored == false ? SyncCommandError.CoverNotFound : null);

                                return isAnswered || commands[0] is not SetVolumeCoverCommand
                                           ? response
                                           : throw new HttpRequestException("The answer is lost.");
                            });

        return answer;
    }

    /// <summary>
    /// Lets the next request with commands fail; later ones are answered
    /// </summary>
    /// <param name="isStored">Whether the server stores the commands before the answer is lost</param>
    /// <param name="isPullFailing">Whether commands and pulls fail until <see cref="RestoreServer"/> is called</param>
    private void LoseAnswer(bool isStored, bool isPullFailing)
    {
        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                if (isStored)
                                {
                                    _collection.Apply(_collection.SentCommands[^1]);
                                }

                                // As in the browser, the request does not fail before the scan has been handled.
                                await Task.Yield();

                                if (isPullFailing == false)
                                {
                                    _collection.StubCommands(_ => null);
                                }

                                throw new HttpRequestException("The answer is lost.");
                            });

        if (isPullFailing)
        {
            Server.Respond(HttpMethod.Get, CollectionServerStub.ChangesPath, HttpStatusCode.ServiceUnavailable);
        }
    }

    /// <summary>
    /// Lets the server answer again
    /// </summary>
    private void RestoreServer()
    {
        _collection.StubCommands(_ => null);
        _collection.StubChanges();
    }

    #endregion // Methods
}