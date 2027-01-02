using System.Net;

using AngleSharp.Dom;

using Bunit;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;

using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests the scan page with its modes. The scanner is not started; the tests raise its event.
/// </summary>
public sealed class ScanPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// ISBN of the volume
    /// </summary>
    private const string Isbn = SyncTestData.Isbn;

    /// <summary>
    /// ISBN of another volume
    /// </summary>
    private const string OtherIsbn = "9783770457007";

    /// <summary>
    /// Title of the volume
    /// </summary>
    private const string Title = "Series – Volume 1";

    /// <summary>
    /// Text of a successful receipt
    /// </summary>
    private const string ReceivedText = "Marked as received";

    /// <summary>
    /// Text of a volume that was already received
    /// </summary>
    private const string AlreadyReceivedText = "Already received. Nothing was changed.";

    /// <summary>
    /// Text of a rejected change
    /// </summary>
    private const string NotSavedText = "The change could not be saved.";

    /// <summary>
    /// Start of the text of a change that is waiting to be sent
    /// </summary>
    private const string WaitingText = "Not sent yet.";

    /// <summary>
    /// Start of the hint after a switch of the mode
    /// </summary>
    private const string SwitchHintText = "If a book is still in front of the camera";

    /// <summary>
    /// Start of the text in the mode Check about problems of receipts
    /// </summary>
    private const string ReceiptProblemText = "Some changes made in Receive may not have been saved.";

    /// <summary>
    /// Text of the button that undoes a receipt
    /// </summary>
    private const string UndoText = "Undo";

    /// <summary>
    /// Selector of the region with the last result
    /// </summary>
    private const string ResultSelector = ".scan-result[role='status']";

    /// <summary>
    /// Selector of the entries of the session list
    /// </summary>
    private const string EntrySelector = ".scan-receipts__item";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Clock, which only moves when a test moves it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Point in time of a receipt by somebody else
    /// </summary>
    private readonly DateTimeOffset _otherReceivedAt = DateTimeOffset.UnixEpoch.AddDays(1);

    /// <summary>
    /// Collection on the stubbed server
    /// </summary>
    private readonly CollectionServerStub _collection;

    /// <summary>
    /// Stub of the JavaScript module for sound and vibration
    /// </summary>
    private readonly BunitJSModuleInterop _feedback;

    /// <summary>
    /// Series of the volumes
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries();

    /// <summary>
    /// Edition of the volumes
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Ordered volume
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Another ordered volume
    /// </summary>
    private readonly VolumeDto _otherVolume;

    /// <summary>
    /// Order with both volumes
    /// </summary>
    private readonly OrderDto _order = SyncTestData.CreateOrder();

    /// <summary>
    /// Open item of the volume
    /// </summary>
    private readonly OrderItemDto _item;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanPageTests"/> class
    /// </summary>
    public ScanPageTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        _collection = new CollectionServerStub(Server);
        _feedback = JSInterop.SetupModule(ScanFeedback.ModulePath);
        _edition = SyncTestData.CreateEdition(_series);
        _volume = SyncTestData.CreateVolume(_edition, 1, Isbn) with
                                                               {
                                                                   Status = VolumeStatus.Ordered
                                                               };
        _otherVolume = SyncTestData.CreateVolume(_edition, 2, OtherIsbn) with
                                                                         {
                                                                             Status = VolumeStatus.Ordered
                                                                         };
        _item = SyncTestData.CreateOrderItem(_order.Id, _volume.Id);

        _collection.Store(_series, _edition, _volume, _otherVolume, _order, _item, SyncTestData.CreateOrderItem(_order.Id, _otherVolume.Id));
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
    /// Names of the given signals in their order
    /// </summary>
    private IEnumerable<object?> Signals => _feedback.Invocations[ScanFeedback.SignalFunction].Select(invocation => invocation.Arguments[0]);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Scanning an ordered volume receives it, delivers its order item, and shows it as result and in the list
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanningOrderedVolumeReceivesIt()
    {
        var cut = await RenderPageAsync();

        Assert.Empty(GetResult(cut));
        Assert.Empty(cut.FindAll(EntrySelector));

        await ScanAsync(cut, Isbn);

        var command = Assert.IsType<MarkVolumeReceivedCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((_volume.Id, _volume.Version), (command.EntityId, command.BaseVersion));
        AssertReceived();
        Assert.Contains(Title, GetResult(cut), StringComparison.Ordinal);
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Equal($"volumes/{_volume.Id}", cut.Find($"{ResultSelector} a").GetAttribute("href"));
        Assert.Contains(Title, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
        Assert.NotNull(FindButton(cut, UndoText));
    }

    /// <summary>
    /// A volume that was not ordered is received as well
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.NotOwned)]
    [InlineData(VolumeStatus.Wishlist)]
    public async Task VolumeWithoutOrderIsReceived(VolumeStatus status)
    {
        StoreStatus(status);
        _collection.Store(_item with
                                {
                                    IsDeleted = true
                                });

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(VolumeStatus.Received, Store.FindVolume(_volume.Id)?.Status);
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// A volume that is already received is not changed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReceivedVolumeShowsNoticeAndSendsNothing()
    {
        StoreStatus(VolumeStatus.Received);

        var cut = await RenderPageAsync();
        var volume = Store.FindVolume(_volume.Id);

        await ScanAsync(cut, Isbn);

        Assert.Contains(Title, GetResult(cut), StringComparison.Ordinal);
        Assert.Contains(AlreadyReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Empty(_collection.SentCommands);
        Assert.Equal(volume, Store.FindVolume(_volume.Id));
        Assert.Empty(cut.FindAll(EntrySelector));
    }

    /// <summary>
    /// A second book is received while the first receipt is unanswered
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NextScanDoesNotWaitForServer()
    {
        var cut = await RenderPageAsync();
        var answer = HoldAnswers();

        await RaiseScanAsync(cut, Isbn);
        await RaiseScanAsync(cut, OtherIsbn);

        Assert.Contains("Series – Volume 2", GetResult(cut), StringComparison.Ordinal);
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Equal(2, cut.FindAll(EntrySelector).Count);
        Assert.Single(_collection.SentCommands);

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Equal([_volume.Id, _otherVolume.Id], _collection.SentCommands.Select(commands => Assert.IsType<MarkVolumeReceivedCommand>(Assert.Single(commands)).EntityId));
        Assert.Equal(["Series – Volume 2", Title], cut.FindAll($"{EntrySelector} .media-summary__title").Select(title => title.TextContent));
    }

    /// <summary>
    /// A book scanned again while its receipt is unanswered is not sent twice, and the notice is replaced if the receipt is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RescanDuringReceiptIsNotSentTwice()
    {
        var cut = await RenderPageAsync();
        var answer = HoldAnswers(_ => SyncCommandError.NotFound);

        await RaiseScanAsync(cut, Isbn);
        await RaiseScanAsync(cut, Isbn);

        Assert.Contains(AlreadyReceivedText, GetResult(cut), StringComparison.Ordinal);

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Single(_collection.SentCommands);
        Assert.Contains(NotSavedText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(AlreadyReceivedText, GetResult(cut), StringComparison.Ordinal);
    }

    /// <summary>
    /// An unanswered receipt is shown as received with the hint that it is waiting, without a button and without a signal of a failure
    /// </summary>
    /// <param name="isStored">Whether the server has stored the receipt</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnansweredReceiptIsWaiting(bool isStored)
    {
        var cut = await RenderPageAsync();

        LoseAnswer(isStored ? 1 : 0);

        await ScanAsync(cut, Isbn);

        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Contains(WaitingText, GetResult(cut), StringComparison.Ordinal);
        Assert.Contains(WaitingText, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll($"{EntrySelector} button"));
        Assert.Equal(VolumeStatus.Received, Store.FindVolume(_volume.Id)?.Status);
        Assert.Equal([nameof(ReceiveOutcome.Received)], Signals);
    }

    /// <summary>
    /// A waiting receipt is sent again with the same command and without an action of the user. It can be undone if the late answer proves that
    /// it is the scan's own. This is not the case if the server had stored it before the answer was lost, because nothing tells whether the volume
    /// was already received then, or if the volume was changed elsewhere, because the undo would restore an outdated status.
    /// </summary>
    /// <param name="isStored">Whether the server has stored the receipt before its answer was lost</param>
    /// <param name="isChangedElsewhere">Whether somebody else has ordered the volume before the scan</param>
    /// <param name="isUndoOffered">Whether the undo is offered</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task WaitingReceiptIsSentAgain(bool isStored, bool isChangedElsewhere, bool isUndoOffered)
    {
        StoreStatus(VolumeStatus.NotOwned);

        var cut = await RenderPageAsync();

        if (isChangedElsewhere)
        {
            _collection.Apply([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered)]);
        }

        LoseAnswer(isStored ? 1 : 0);

        await ScanAsync(cut, Isbn);

        RestoreServer();

        await RetryAsync(cut);

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(WaitingText, cut.Markup, StringComparison.Ordinal);
        Assert.Equal(isUndoOffered, FindButton(cut, UndoText) != null);
        AssertReceived();
        Assert.Equal([nameof(ReceiveOutcome.Received)], Signals);
    }

    /// <summary>
    /// Five volumes scanned without a connection are sent in one request as soon as it returns, in the order of the scans and with their times
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FiveOfflineScansAreSentWhenConnectionReturns()
    {
        string[] isbns = [Isbn, OtherIsbn, "9783551756367", "9783753945811", "9783551790026"];
        VolumeDto[] volumes = [_volume, _otherVolume, .. isbns.Skip(2).Select((isbn, index) => SyncTestData.CreateVolume(_edition, index + 3, isbn))];

        _collection.Store(volumes);
        _collection.Time = DateTimeOffset.MaxValue;

        var cut = await RenderPageAsync();
        var connectivity = Services.GetRequiredService<ConnectivityService>();
        var scannedAt = new List<DateTimeOffset?>();

        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);
        FailPulls();
        connectivity.OnConnectivityChanged(false);

        foreach (var isbn in isbns)
        {
            _timeProvider.Advance(TimeSpan.FromMinutes(1));
            scannedAt.Add(_timeProvider.GetUtcNow());

            await ScanAsync(cut, isbn);
        }

        Assert.Equal(5, Store.WaitingCount);

        _timeProvider.Advance(TimeSpan.FromHours(3));

        RestoreServer();

        var requestCount = _collection.SentCommands.Count;

        connectivity.OnConnectivityChanged(true);

        await WaitUntilSentAsync(cut);

        Assert.Equal(requestCount + 1, _collection.SentCommands.Count);
        Assert.Equal(volumes.Select(volume => volume.Id), _collection.SentCommands[^1].Select(command => command.EntityId));
        Assert.Equal(scannedAt, volumes.Select(volume => Store.FindVolume(volume.Id)?.ReceivedAt));
        Assert.Equal(5, cut.FindAll($"{EntrySelector} button").Count);
    }

    /// <summary>
    /// A receipt rejected after the user has left the page is reported by the notice of the layout
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectionAfterLeavingPageIsReported()
    {
        var cut = await RenderPageAsync();
        var answer = HoldAnswers(_ => SyncCommandError.NotFound);

        await RaiseScanAsync(cut, Isbn);
        await DisposeComponentsAsync();

        answer.SetResult();

        await Polling.UntilAsync(() => Store.Refusals.Count == 1);

        var notice = Render<OutboxNotice>();

        Assert.Equal(Title, notice.Find("li a").TextContent);
        Assert.Contains(NotSavedText, notice.Find("li").TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// A rejected receipt is reported with the title of the volume and cannot be undone or repeated
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedReceiptIsReported()
    {
        var cut = await RenderPageAsync();

        DeleteVolumeOnServer();

        await ScanAsync(cut, Isbn);

        var entry = Assert.Single(cut.FindAll(EntrySelector)).TextContent;

        Assert.All([GetResult(cut), entry],
                   text =>
                   {
                       Assert.Contains(Title, text, StringComparison.Ordinal);
                       Assert.Contains(NotSavedText, text, StringComparison.Ordinal);
                       Assert.DoesNotContain(ReceivedText, text, StringComparison.Ordinal);
                   });
        Assert.Empty(cut.FindAll($"{EntrySelector} button"));
        Assert.Equal([nameof(ReceiveOutcome.Received), nameof(ReceiveOutcome.Failed)], Signals);
    }

    /// <summary>
    /// Scanning a book again whose undo is waiting receives it with a new command after the undo, whatever the server has stored of it. The new
    /// receipt can be undone, because the page knows the status it has replaced.
    /// </summary>
    /// <param name="previousStatus">Status before the first scan</param>
    /// <param name="storedCommands">Number of commands of the undo the server has stored</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.Ordered, 1)]
    [InlineData(VolumeStatus.Ordered, 0)]
    [InlineData(VolumeStatus.Wishlist, 2)]
    [InlineData(VolumeStatus.Wishlist, 1)]
    [InlineData(VolumeStatus.Wishlist, 0)]
    public async Task RescanAfterWaitingUndoReceivesVolume(VolumeStatus previousStatus, int storedCommands)
    {
        StoreStatus(previousStatus);

        var laterItem = StoreLaterItem();
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(storedCommands);

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        Assert.Contains(WaitingText, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
        Assert.Equal(previousStatus, Store.FindVolume(_volume.Id)?.Status);

        RestoreServer();

        await ScanAsync(cut, Isbn);

        Assert.Equal(_collection.SentCommands[1].Select(command => command.CommandId), _collection.SentCommands[2].SkipLast(1).Select(command => command.CommandId));
        AssertNewReceipt();
        AssertReceived();
        Assert.Null(Store.GetOrderItemsOfVolume(_volume.Id).Single(item => item.Id == laterItem.Id).DeliveredAt);

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        AssertOpen(previousStatus);
    }

    /// <summary>
    /// While an undo was waiting, the book was received elsewhere and is then scanned here again, before the page knows about it. This must not
    /// offer to undo the receipt of somebody else.
    /// </summary>
    /// <param name="storedCommands">Number of commands of the undo the server has stored</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public async Task UndoIsNotOfferedIfVolumeWasReceivedElsewhereDuringWaitingUndo(int storedCommands)
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(storedCommands);

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        RestoreServer();

        ReceiveElsewhere();

        await ScanAsync(cut, Isbn);

        AssertNewReceipt();
        AssertReceivedWithoutUndo(cut, _otherReceivedAt);
    }

    /// <summary>
    /// If the status was changed elsewhere after the server had stored a waiting undo, the undo of a further scan restores this status and not an older one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndoRestoresStatusChangedElsewhereAfterWaitingUndo()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(1, true);

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        RestoreServer();

        _collection.Apply([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.NotOwned)]);

        await PullAsync(cut);

        await ScanAsync(cut, Isbn);

        AssertReceived();

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        AssertOpen(VolumeStatus.NotOwned);
    }

    /// <summary>
    /// Scanning a book again whose receipt is waiting sends nothing: the book is already received. This also applies while the receipt is being
    /// sent again.
    /// </summary>
    /// <param name="isRepeating">Whether the book is scanned during the repetition</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RescanOfWaitingReceiptSendsNothing(bool isRepeating)
    {
        var cut = await RenderPageAsync();

        LoseAnswer(0);

        await ScanAsync(cut, Isbn);

        var answer = HoldAnswers();

        if (isRepeating)
        {
            _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

            await WaitUntilAsync(cut, () => _collection.SentCommands.Count == 2);
        }

        await RaiseScanAsync(cut, Isbn);

        Assert.Contains(AlreadyReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Equal(1, Store.WaitingCount);

        answer.SetResult();

        if (isRepeating == false)
        {
            _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));
        }

        await WaitUntilSentAsync(cut);

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Single(cut.FindAll(EntrySelector));
        AssertReceived();
    }

    /// <summary>
    /// An undo restores the status before the scan, reopens the order item, and removes the entry and the result
    /// </summary>
    /// <param name="previousStatus">Status before the scan</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.Ordered)]
    [InlineData(VolumeStatus.Wishlist)]
    [InlineData(VolumeStatus.NotOwned)]
    public async Task UndoRestoresVolumeAndOrderItem(VolumeStatus previousStatus)
    {
        StoreStatus(previousStatus);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        AssertReceived();

        await ClickAsync(cut, UndoText);

        Assert.Empty(GetResult(cut));

        await WaitForAnswersAsync(cut);

        AssertOpen(previousStatus);
        Assert.Empty(cut.FindAll(EntrySelector));
    }

    /// <summary>
    /// The undo keeps the result of another volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndoKeepsResultOfOtherVolume()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);
        await ScanAsync(cut, OtherIsbn);
        await ClickAsync(cut, $"{UndoText}: {Title}");

        await WaitForAnswersAsync(cut);

        Assert.Contains("Series – Volume 2", GetResult(cut), StringComparison.Ordinal);
        Assert.Contains("Series – Volume 2", Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// A volume that is no longer received cannot be undone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndoIsNotOfferedAfterVolumeChangedElsewhere()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.NotNull(FindButton(cut, UndoText));

        _collection.Apply([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered)]);

        await PullAsync(cut);

        Assert.Single(cut.FindAll(EntrySelector));
        Assert.Empty(cut.FindAll($"{EntrySelector} button"));
    }

    /// <summary>
    /// A receipt cannot be undone if the volume was set back and received again elsewhere after the scan, because the undo would revert the
    /// receipt of somebody else
    /// </summary>
    /// <param name="isPullFailing">Whether the pull after the scan failed, so that the page does not know the time of its own receipt</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UndoIsNotOfferedAfterVolumeWasReceivedElsewhere(bool isPullFailing)
    {
        var cut = await RenderPageAsync();

        if (isPullFailing)
        {
            FailPulls();
        }

        await ScanAsync(cut, Isbn);

        Assert.NotNull(FindButton(cut, UndoText));

        RestoreServer();

        ReceiveElsewhere();

        await ScanAsync(cut, OtherIsbn);

        AssertReceived(_otherReceivedAt);
        Assert.Equal(2, cut.FindAll(EntrySelector).Count);
        Assert.Equal($"{UndoText}: Series – Volume 2", Assert.Single(cut.FindAll($"{EntrySelector} button")).GetAttribute("aria-label"));
    }

    /// <summary>
    /// A receipt can still be undone if another value of the volume was changed elsewhere after the scan
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndoIsOfferedAfterOtherValueWasChangedElsewhere()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        _collection.Apply([VolumeCommands.SetCover(_volume, Guid.CreateVersion7())]);

        await PullAsync(cut);

        Assert.NotNull(Store.FindVolume(_volume.Id)?.CoverImageId);

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        AssertOpen(VolumeStatus.Ordered);
        Assert.Empty(cut.FindAll(EntrySelector));
    }

    /// <summary>
    /// A receipt can be undone while pulls fail and after they work again, although the page only then learns the time stored by the server
    /// </summary>
    /// <param name="isPulled">Whether a pull succeeds before the undo</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UndoIsOfferedAfterFailedPull(bool isPulled)
    {
        var cut = await RenderPageAsync();

        FailPulls();

        await ScanAsync(cut, Isbn);

        Assert.NotNull(FindButton(cut, UndoText));

        RestoreServer();

        if (isPulled)
        {
            await PullAsync(cut);

            // A later version must not hide that the receipt is still the same.
            _collection.Apply([VolumeCommands.SetCover(_volume, Guid.CreateVersion7())]);

            await PullAsync(cut);
        }

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        AssertOpen(VolumeStatus.Ordered);
        Assert.Empty(cut.FindAll(EntrySelector));
    }

    /// <summary>
    /// A waiting undo is sent like every other waiting change, also if somebody else has received the volume again in the meantime: the last
    /// write wins. If the server had stored it before, the later receipt stays.
    /// </summary>
    /// <param name="storedCommands">Number of commands of the undo the server has stored</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task WaitingUndoIsSentAfterVolumeWasReceivedElsewhere(int storedCommands)
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(storedCommands, true);

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        RestoreServer();

        ReceiveElsewhere();

        await RetryAsync(cut);

        Assert.Equal(_collection.SentCommands[1], _collection.SentCommands[2]);
        Assert.Empty(cut.FindAll(EntrySelector));

        if (storedCommands == 0)
        {
            AssertOpen(VolumeStatus.Ordered);
        }
        else
        {
            AssertReceived(_otherReceivedAt);
        }
    }

    /// <summary>
    /// A receipt cannot be undone if the volume was changed elsewhere before the scan and the page did not know it. The undo would revert
    /// the receipt of somebody else or restore an outdated status.
    /// </summary>
    /// <param name="shownStatus">Status the page shows before the scan</param>
    /// <param name="storedStatus">Status stored in the meantime</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.Ordered, VolumeStatus.Received)]
    [InlineData(VolumeStatus.NotOwned, VolumeStatus.Received)]
    [InlineData(VolumeStatus.NotOwned, VolumeStatus.Ordered)]
    public async Task UndoIsNotOfferedIfVolumeWasChangedBeforeScan(VolumeStatus shownStatus, VolumeStatus storedStatus)
    {
        StoreStatus(shownStatus);

        var cut = await RenderPageAsync();

        _collection.Apply([SyncTestData.CreateStatusCommand(_volume, storedStatus)]);

        await ScanAsync(cut, Isbn);

        AssertReceivedWithoutUndo(cut);
    }

    /// <summary>
    /// A receipt cannot be undone if its first answer was lost and the volume was already received elsewhere, whatever the page learns in
    /// the meantime
    /// </summary>
    /// <param name="isPullFailing">Whether the page does not learn about the receipt of somebody else before the repetition</param>
    /// <param name="storedCommands">Number of commands the server has stored before the answer was lost</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    public async Task UndoIsNotOfferedIfWaitingReceiptMayBeFromElsewhere(bool isPullFailing, int storedCommands)
    {
        var cut = await RenderPageAsync();

        _collection.Apply([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Received)]);

        LoseAnswer(storedCommands, isPullFailing);

        await ScanAsync(cut, Isbn);
        await PullAsync(cut);

        RestoreServer();

        await RetryAsync(cut);

        AssertReceivedWithoutUndo(cut);
    }

    /// <summary>
    /// A waiting undo is sent again with the same commands and without an action of the user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WaitingUndoIsSentAgainWithSameCommands()
    {
        StoreStatus(VolumeStatus.Wishlist);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        LoseAnswer(1);

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        Assert.Contains(WaitingText, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);

        RestoreServer();

        await RetryAsync(cut);

        Assert.Equal(2, _collection.SentCommands[1].Count);
        Assert.Equal(_collection.SentCommands[1].Select(command => command.CommandId), _collection.SentCommands[2].Select(command => command.CommandId));
        AssertOpen(VolumeStatus.Wishlist);
        Assert.Empty(cut.FindAll(EntrySelector));
        Assert.Equal([nameof(ReceiveOutcome.Received)], Signals);
    }

    /// <summary>
    /// A rejected undo is reported at the entry, without a button and without a signal
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedUndoIsReported()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        DeleteVolumeOnServer();

        await ClickAsync(cut, UndoText);

        await WaitForAnswersAsync(cut);

        Assert.Contains(NotSavedText, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll($"{EntrySelector} button"));
        Assert.Equal([nameof(ReceiveOutcome.Received)], Signals);
    }

    /// <summary>
    /// The answer to an undo does not remove a receipt that was scanned in the meantime
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanDuringUndoKeepsNewReceipt()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var answer = HoldAnswers();

        await ClickAsync(cut, UndoText);
        await RaiseScanAsync(cut, Isbn);

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Equal(3, _collection.SentCommands.Count);
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.Contains(Title, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
        AssertReceived();
    }

    /// <summary>
    /// A book scanned again during an undo cannot be undone if the undo did not reach the server and the book was received elsewhere. The
    /// server then answers the scan with "applied", because the other receipt led to the version the undo would have led to.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndoIsNotOfferedIfScanDuringLostUndoMeetsOtherReceipt()
    {
        StoreStatus(VolumeStatus.Wishlist);

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        var failure = new TaskCompletionSource();

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                await failure.Task;

                                throw new HttpRequestException("The request is lost.");
                            });

        await ClickAsync(cut, UndoText);

        RestoreServer();

        await RaiseScanAsync(cut, Isbn);

        ReceiveElsewhere();

        failure.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Equal(3, _collection.SentCommands.Count);
        AssertReceivedWithoutUndo(cut, _otherReceivedAt);

        // This leads to the version an own receipt would have had.
        _collection.Apply([VolumeCommands.SetCover(_volume, Guid.CreateVersion7())]);

        await PullAsync(cut);

        AssertReceivedWithoutUndo(cut, _otherReceivedAt);
    }

    /// <summary>
    /// The buttons are locked for a moment after a scan, because a new entry moves them under the finger
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ButtonsAreLockedAfterScan()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        await UnlockAsync(cut);

        Assert.False(FindButton(cut, $"{UndoText}: {Title}")?.HasAttribute("disabled"));

        await ScanAsync(cut, OtherIsbn);

        Assert.All(cut.FindAll($"{EntrySelector} button"), button => Assert.True(button.HasAttribute("disabled")));

        await UnlockAsync(cut);

        Assert.All(cut.FindAll($"{EntrySelector} button"), button => Assert.False(button.HasAttribute("disabled")));
    }

    /// <summary>
    /// The accessible names of the buttons tell the entries apart
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ButtonsNameTheirVolume()
    {
        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        await ScanAsync(cut, OtherIsbn);

        Assert.Equal([$"{UndoText}: Series – Volume 2", $"{UndoText}: {Title}"],
                     cut.FindAll($"{EntrySelector} button").Select(button => button.GetAttribute("aria-label")));
    }

    /// <summary>
    /// The result and the list are still shown after the user has opened another page and come back, and a request outlives the page
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SessionIsKeptWhenPageIsLeft()
    {
        var cut = await RenderPageAsync();
        var answer = HoldAnswers();

        await RaiseScanAsync(cut, Isbn);
        await DisposeComponentsAsync();

        answer.SetResult();

        cut = Render<ScanPage>();

        await WaitForAnswersAsync(cut);

        Assert.Contains(Title, GetResult(cut), StringComparison.Ordinal);
        Assert.NotNull(FindButton(cut, UndoText));
        AssertReceived();
    }

    /// <summary>
    /// The page starts in the mode Receive, and a switched mode is kept when the page is left
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ModeIsSwitchedAndKept()
    {
        var cut = await RenderPageAsync();

        AssertPressed(cut, "Receive", "Check");

        await SwitchModeAsync(cut, "Check");

        AssertPressed(cut, "Check", "Receive");

        await DisposeComponentsAsync();

        cut = Render<ScanPage>();

        AssertPressed(cut, "Check", "Receive");

        await ScanAsync(cut, Isbn);

        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A switch removes the result of the other mode, explains how to scan the same book again, and keeps the camera running
    /// </summary>
    /// <param name="first">Mode of the first scan</param>
    /// <param name="second">Mode of the second scan</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("Receive", "Check")]
    [InlineData("Check", "Receive")]
    public async Task SwitchingModeRemovesResult(string first, string second)
    {
        var cut = await RenderPageAsync();
        var scanner = cut.FindComponent<BarcodeScanner>().Instance;

        await SwitchModeAsync(cut, first);

        Assert.Empty(GetResult(cut));

        await ScanAsync(cut, Isbn);

        Assert.Contains(Title, GetResult(cut), StringComparison.Ordinal);

        await SwitchModeAsync(cut, second);

        Assert.StartsWith(SwitchHintText, GetResult(cut), StringComparison.Ordinal);

        await ScanAsync(cut, OtherIsbn);

        Assert.DoesNotContain(SwitchHintText, GetResult(cut), StringComparison.Ordinal);
        Assert.Contains("Series – Volume 2", GetResult(cut), StringComparison.Ordinal);
        Assert.Same(scanner, cut.FindComponent<BarcodeScanner>().Instance);
    }

    /// <summary>
    /// A receipt that is rejected after a switch to the mode Check is reported there with a text instead of a signal, and not by the notice as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailureDuringCheckIsShownWithoutSignal()
    {
        var cut = await RenderPageAsync();
        var answer = HoldAnswers(_ => SyncCommandError.NotFound);

        await RaiseScanAsync(cut, Isbn);
        await SwitchModeAsync(cut, "Check");

        Assert.DoesNotContain(ReceiptProblemText, cut.Markup, StringComparison.Ordinal);

        answer.SetResult();

        await WaitForAnswersAsync(cut);

        Assert.Contains(cut.FindAll("[role='alert']"), alert => alert.TextContent.StartsWith(ReceiptProblemText, StringComparison.Ordinal));
        Assert.Empty(cut.FindAll(EntrySelector));
        Assert.Equal([nameof(ReceiveOutcome.Received)], Signals);
        Assert.Empty(Store.Refusals);

        await SwitchModeAsync(cut, "Receive");

        Assert.DoesNotContain(ReceiptProblemText, cut.Markup, StringComparison.Ordinal);
        Assert.Contains(NotSavedText, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every outcome has a signal of its own
    /// </summary>
    /// <param name="status">Status of the scanned volume, or <see langword="null"/> if no volume has the ISBN</param>
    /// <param name="outcome">Expected outcome</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.Ordered, ReceiveOutcome.Received)]
    [InlineData(VolumeStatus.Received, ReceiveOutcome.AlreadyReceived)]
    [InlineData(null, ReceiveOutcome.UnknownIsbn)]
    public async Task OutcomeIsSignalled(VolumeStatus? status, ReceiveOutcome outcome)
    {
        _collection.Store(_volume with
                                  {
                                      Status = status ?? VolumeStatus.Ordered,
                                      Isbn = status == null ? null : Isbn
                                  });

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal([outcome.ToString()], Signals);
    }

    /// <summary>
    /// Scanning works without feedback
    /// </summary>
    /// <param name="isImportFailing">Whether the module cannot be loaded; otherwise its signal fails</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailingFeedbackDoesNotStopScanning(bool isImportFailing)
    {
        if (isImportFailing)
        {
            JSInterop.AddInvocationHandler(new FailingImportHandler());
        }
        else
        {
            _feedback.SetupVoid(ScanFeedback.SignalFunction, _ => true)
                     .SetException(new JSException("The signal failed."));
        }

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal(isImportFailing ? 0 : 1, Signals.Count());
        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        AssertReceived();
    }

    /// <summary>
    /// The scanner is shown after the feedback waits for the tap, because the tap that starts the camera also allows the sound
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScannerIsShownAfterFeedbackHasStarted()
    {
        var import = new PendingImportHandler(ScanFeedback.ModulePath);
        var module = new RecordingModule();

        JSInterop.AddInvocationHandler(import);

        var cut = await RenderPageAsync();

        Assert.False(cut.HasComponent<BarcodeScanner>());
        Assert.NotNull(cut.Find(".loading-indicator"));

        import.Complete(module);

        cut.WaitForState(() => cut.HasComponent<BarcodeScanner>());

        Assert.Equal([ScanFeedback.StartFunction], module.Calls);
    }

    /// <summary>
    /// Leaving the page releases the sound
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LeavingPageStopsFeedback()
    {
        await RenderPageAsync();

        _feedback.VerifyInvoke(ScanFeedback.StartFunction);
        _feedback.VerifyNotInvoke(ScanFeedback.StopFunction);

        await DisposeComponentsAsync();

        _feedback.VerifyInvoke(ScanFeedback.StopFunction);
    }

    /// <summary>
    /// The feedback does not start if the page was left while the module was loaded
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LeavingPageDuringImportDoesNotStartFeedback()
    {
        var import = new PendingImportHandler(ScanFeedback.ModulePath);
        var module = new RecordingModule();

        JSInterop.AddInvocationHandler(import);

        var start = Services.GetRequiredService<ScanFeedback>().StartAsync();

        await RenderPageAsync();
        await DisposeComponentsAsync();

        import.Complete(module);

        await start;

        Assert.DoesNotContain(ScanFeedback.StartFunction, module.Calls);
    }

    /// <summary>
    /// The scanned volume is shown with its cover, or with a placeholder if it has none
    /// </summary>
    /// <param name="hasCover">Whether the volume has a cover</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ScannedVolumeShowsCover(bool hasCover)
    {
        var coverId = Guid.CreateVersion7();

        _collection.Store(_volume with
                                  {
                                      CoverImageId = hasCover ? coverId : null
                                  });

        var cut = await RenderPageAsync();

        await ScanAsync(cut, Isbn);

        Assert.All([ResultSelector, EntrySelector],
                   selector =>
                   {
                       var cover = cut.Find($"{selector} .media-summary__cover");

                       Assert.Equal(hasCover ? $"api/covers/{coverId}" : null, cover.GetAttribute("src"));
                   });
    }

    /// <summary>
    /// The scanner is not shown before the collection is loaded, because every ISBN would be unknown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LoadingIsShownUntilCollectionIsLoaded()
    {
        var cut = Render<ScanPage>();

        Assert.NotNull(cut.Find(".loading-indicator"));
        Assert.False(cut.HasComponent<BarcodeScanner>());

        await PullAsync(cut);

        Assert.Empty(cut.FindAll(".loading-indicator"));
        Assert.True(cut.HasComponent<BarcodeScanner>());
    }

    /// <summary>
    /// If the collection could not be loaded, the application can be loaded again instead of scanning
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LoadFailureOffersReload()
    {
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        var cut = await RenderPageAsync();

        Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        Assert.False(cut.HasComponent<BarcodeScanner>());

        await cut.Find("button").ClickAsync();

        Assert.True(Assert.Single(Navigation.History).Options.ForceLoad);
    }

    /// <summary>
    /// The mode Check shows whether the volume is owned, ordered, pre-ordered or missing
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <param name="daysUntilRelease">Days until the release</param>
    /// <param name="expected">Expected lines below the title</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.Received, -1, "Owned")]
    [InlineData(VolumeStatus.Ordered, 0, "Ordered")]
    [InlineData(VolumeStatus.Ordered, 1, "Pre-ordered")]
    [InlineData(VolumeStatus.NotOwned, 1, "Missing")]
    [InlineData(VolumeStatus.Wishlist, 1, "Missing, Wishlist")]
    public async Task CheckShowsStatus(VolumeStatus status, int daysUntilRelease, string expected)
    {
        _collection.Store(_volume with
                                  {
                                      Status = status,
                                      ReleaseDate = new DateOnly(2026, 12, 31).AddDays(daysUntilRelease)
                                  });

        var cut = await RenderCheckAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal($"volumes/{_volume.Id}", cut.Find($"{ResultSelector} a").GetAttribute("href"));
        Assert.Equal(expected, GetCheckedStatus(cut));
    }

    /// <summary>
    /// The mode Check shows an ISBN no volume has, and a way to search for the volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CheckShowsUnknownIsbn()
    {
        var cut = await RenderCheckAsync();

        await ScanAsync(cut, "9783551790026");

        Assert.Contains("No volume has the ISBN 9783551790026.", GetResult(cut), StringComparison.Ordinal);
        Assert.Contains("without an ISBN", GetResult(cut), StringComparison.Ordinal);
        Assert.Equal("series", cut.Find($"{ResultSelector} a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("h2"));
    }

    /// <summary>
    /// The mode Check lists the missing volumes of all editions, or says that there are none
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CheckShowsMissingVolumes()
    {
        var otherEdition = SyncTestData.CreateEdition(_series) with
                                                               {
                                                                   Name = "Other edition"
                                                               };
        var cut = await RenderCheckAsync();

        await ScanAsync(cut, Isbn);

        Assert.Contains("No recorded volume of this series is missing.", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".volume-tile"));

        _collection.Store(otherEdition, SyncTestData.CreateVolume(otherEdition, 7), SyncTestData.CreateVolume(_edition, 4), SyncTestData.CreateVolume(_edition, 3));

        await PullAsync(cut);

        Assert.Equal(["Edition", "Other edition"], cut.FindAll("h3").Select(heading => heading.TextContent));
        Assert.Equal(["3", "4", "7"], cut.FindAll(".volume-tile__text").Select(text => text.TextContent));
        Assert.DoesNotContain("No recorded volume", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll($"{ResultSelector} .volume-tile"));
    }

    /// <summary>
    /// The scanned volume is listed if it is the only missing one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScannedMissingVolumeIsListed()
    {
        StoreStatus(VolumeStatus.NotOwned);

        var cut = await RenderCheckAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal($"volumes/{_volume.Id}", Assert.Single(cut.FindAll(".volume-tile")).GetAttribute("href"));
        Assert.DoesNotContain("No recorded volume", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// The mode Check shows the complete result at once, without a request and without a change
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CheckSendsNoRequest()
    {
        var missing = SyncTestData.CreateVolume(_edition, 3);

        _collection.Store(missing);

        var cut = await RenderCheckAsync();
        var requestCount = Server.Requests.Count;

        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        await RaiseScanAsync(cut, Isbn);

        Assert.Equal("Ordered", GetCheckedStatus(cut));
        Assert.Equal($"volumes/{missing.Id}", Assert.Single(cut.FindAll(".volume-tile")).GetAttribute("href"));
        Assert.Equal(requestCount, Server.Requests.Count);
        Assert.Equal(_volume, Store.FindVolume(_volume.Id));
        Assert.Empty(Session.Receipts);
    }

    /// <summary>
    /// The shown status follows a later change of the collection
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CheckFollowsCollection()
    {
        var cut = await RenderCheckAsync();

        await ScanAsync(cut, Isbn);

        Assert.Equal("Ordered", GetCheckedStatus(cut));

        StoreStatus(VolumeStatus.Received);

        await PullAsync(cut);

        Assert.Equal("Owned", GetCheckedStatus(cut));
    }

    /// <summary>
    /// The mode Check is silent
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CheckGivesNoSignal()
    {
        var cut = await RenderCheckAsync();

        await ScanAsync(cut, Isbn);
        await ScanAsync(cut, "9783551790026");

        Assert.Empty(Signals);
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
    /// Gets the lines below the title and the edition of the result in the mode Check
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The lines separated by commas</returns>
    private static string GetCheckedStatus(IRenderedComponent<ScanPage> cut)
    {
        return string.Join(", ", cut.Find($"{ResultSelector} .media-summary__text").Children.Skip(2).Select(line => line.TextContent.Trim()));
    }

    /// <summary>
    /// Finds a button of the session list
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="name">Start of the accessible name</param>
    /// <returns>The first matching button, or <see langword="null"/> if there is none</returns>
    private static IElement? FindButton(IRenderedComponent<ScanPage> cut, string name)
    {
        return cut.FindAll($"{EntrySelector} button")
                  .FirstOrDefault(button => button.GetAttribute("aria-label")?.StartsWith(name, StringComparison.Ordinal) == true);
    }

    /// <summary>
    /// Asserts which mode is selected
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="pressed">Text of the selected mode</param>
    /// <param name="released">Text of the other mode</param>
    private static void AssertPressed(IRenderedComponent<ScanPage> cut, string pressed, string released)
    {
        var buttons = cut.FindAll("[role='group'] button").ToDictionary(button => button.TextContent, button => button.GetAttribute("aria-pressed"));

        Assert.Equal(2, buttons.Count);
        Assert.Equal(("true", "false"), (buttons[pressed], buttons[released]));
    }

    /// <summary>
    /// Selects a mode
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="mode">Text of the mode</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static Task SwitchModeAsync(IRenderedComponent<ScanPage> cut, string mode)
    {
        return cut.FindAll("[role='group'] button").Single(button => button.TextContent == mode).ClickAsync();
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
    /// Waits until a condition is met
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="condition">Condition</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Answers and timers continue on other threads than the test, but only on the dispatcher of the renderer, as in the browser on its
    /// only thread. The condition is therefore checked there: it never sees a half processed answer, and everything that follows the
    /// change without a pause, such as the rendering, the start of the lock and the signal, is finished as well.
    /// </remarks>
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
    /// Loads the collection and renders the page in the mode Check
    /// </summary>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<ScanPage>> RenderCheckAsync()
    {
        var cut = await RenderPageAsync();

        await SwitchModeAsync(cut, "Check");

        return cut;
    }

    /// <summary>
    /// Scans an ISBN and waits until every change is answered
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
    /// Waits until the first attempt of every change of the session has ended and the page has processed the answers
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task WaitForAnswersAsync(IRenderedComponent<ScanPage> cut)
    {
        return WaitUntilAsync(cut, () => Session.Receipts.All(receipt => receipt.IsRunning == false || receipt.IsWaiting));
    }

    /// <summary>
    /// Waits until the server has answered every change and the page has processed the answers
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task WaitUntilSentAsync(IRenderedComponent<ScanPage> cut)
    {
        return WaitUntilAsync(cut, () => Store.WaitingCount == 0 && Session.Receipts.All(receipt => receipt.IsRunning == false));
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
    /// Ends the lock and clicks a button of the session list
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="name">Start of the accessible name</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ClickAsync(IRenderedComponent<ScanPage> cut, string name)
    {
        await UnlockAsync(cut);

        var button = FindButton(cut, name);

        Assert.NotNull(button);
        Assert.False(button.HasAttribute("disabled"));

        await button.ClickAsync();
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
    /// Stores the volume with another status on the server
    /// </summary>
    /// <param name="status">Status</param>
    private void StoreStatus(VolumeStatus status)
    {
        _collection.Store(_volume with
                                  {
                                      Status = status,
                                      ReceivedAt = status == VolumeStatus.Received
                                                       ? DateTimeOffset.UnixEpoch
                                                       : null
                                  });
    }

    /// <summary>
    /// Stores a second open item of the volume on the server, which a receipt must not deliver
    /// </summary>
    /// <returns>The item</returns>
    private OrderItemDto StoreLaterItem()
    {
        var item = SyncTestData.CreateOrderItem(_order.Id, _volume.Id, Guid.CreateVersion7(DateTimeOffset.UtcNow.AddDays(1)));

        _collection.Store(item);

        return item;
    }

    /// <summary>
    /// Lets the server reject every command, because somebody else has deleted the volume
    /// </summary>
    private void DeleteVolumeOnServer()
    {
        _collection.Store(_volume with
                                  {
                                      IsDeleted = true
                                  });

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                var commands = _collection.SentCommands[^1];

                                // As in the browser, the answer does not arrive before the scan has been handled.
                                await Task.Yield();

                                return _collection.CreateResponse(commands, _ => SyncCommandError.NotFound);
                            });
    }

    /// <summary>
    /// Holds back the answers to commands
    /// </summary>
    /// <param name="reject">Returns the reason of rejecting a command, or <see langword="null"/> to apply every command</param>
    /// <returns>Releases all answers</returns>
    private TaskCompletionSource HoldAnswers(Func<SyncCommand, SyncCommandError?>? reject = null)
    {
        var answer = new TaskCompletionSource();

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                var commands = _collection.SentCommands[^1];

                                await answer.Task;

                                return _collection.CreateResponse(commands, reject ?? (_ => null));
                            });

        return answer;
    }

    /// <summary>
    /// Lets the server store only the first commands of a request and lose the answer
    /// </summary>
    /// <param name="storedCommands">Number of stored commands</param>
    /// <param name="isPullFailing">Whether pulls fail as well</param>
    private void LoseAnswer(int storedCommands, bool isPullFailing = false)
    {
        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                _collection.Apply(_collection.SentCommands[^1].Take(storedCommands).ToList());

                                // As in the browser, the request does not fail before the scan has been handled.
                                await Task.Yield();

                                throw new HttpRequestException("The answer is lost.");
                            });

        if (isPullFailing)
        {
            FailPulls();
        }
    }

    /// <summary>
    /// Lets pulls fail
    /// </summary>
    private void FailPulls()
    {
        Server.Respond(HttpMethod.Get, CollectionServerStub.ChangesPath, HttpStatusCode.ServiceUnavailable);
    }

    /// <summary>
    /// Stores that somebody else has set the volume back and received it again
    /// </summary>
    private void ReceiveElsewhere()
    {
        _collection.Time = _otherReceivedAt;
        _collection.Apply([
                              SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered),
                              SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Received)
                          ]);
    }

    /// <summary>
    /// Lets the server answer again
    /// </summary>
    private void RestoreServer()
    {
        _collection.StubCommands(_ => null);
        _collection.StubChanges();
    }

    /// <summary>
    /// Asserts that the last command is a new receipt
    /// </summary>
    private void AssertNewReceipt()
    {
        var command = Assert.IsType<MarkVolumeReceivedCommand>(_collection.SentCommands[^1][^1]);
        var earlierIds = _collection.SentCommands.SkipLast(1).SelectMany(commands => commands).Select(earlier => earlier.CommandId);

        Assert.DoesNotContain(command.CommandId, earlierIds);
    }

    /// <summary>
    /// Asserts that the volume is received and its item delivered by this receipt, as returned by the last pull
    /// </summary>
    /// <param name="receivedAt">Point in time of the receipt, or <see langword="null"/> if it is the one of the scan</param>
    private void AssertReceived(DateTimeOffset? receivedAt = null)
    {
        var volume = Store.FindVolume(_volume.Id);

        Assert.Equal(VolumeStatus.Received, volume?.Status);
        Assert.Equal(receivedAt ?? DateTimeOffset.UnixEpoch, volume?.ReceivedAt);
        Assert.Equal(receivedAt ?? DateTimeOffset.UnixEpoch, Store.GetOrderItemsOfVolume(_volume.Id).Single(item => item.Id == _item.Id).DeliveredAt);
    }

    /// <summary>
    /// Asserts that the volume is received and its entry is shown without a problem and without a button
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="receivedAt">Point in time of the receipt, or <see langword="null"/> if it is the one of the scan</param>
    private void AssertReceivedWithoutUndo(IRenderedComponent<ScanPage> cut, DateTimeOffset? receivedAt = null)
    {
        AssertReceived(receivedAt);

        Assert.Contains(ReceivedText, GetResult(cut), StringComparison.Ordinal);
        Assert.DoesNotContain(WaitingText, Assert.Single(cut.FindAll(EntrySelector)).TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll($"{EntrySelector} button"));
    }

    /// <summary>
    /// Asserts that the volume has the status before the scan and all its items are open, as returned by the last pull
    /// </summary>
    /// <param name="status">Status before the scan</param>
    private void AssertOpen(VolumeStatus status)
    {
        var volume = Store.FindVolume(_volume.Id);

        Assert.Equal((status, null), (volume?.Status, volume?.ReceivedAt));
        Assert.All(Store.GetOrderItemsOfVolume(_volume.Id), item => Assert.Null(item.DeliveredAt));
    }

    #endregion // Methods
}