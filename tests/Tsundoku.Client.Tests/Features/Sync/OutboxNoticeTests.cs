using Bunit;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the notice about refused changes
/// </summary>
public sealed class OutboxNoticeTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Text of a change of a deleted entry
    /// </summary>
    private const string DeletedText = "The change was not saved because the entry was deleted in the meantime.";

    /// <summary>
    /// Text of a change that was refused for another reason
    /// </summary>
    private const string NotSavedText = "The change could not be saved.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Clock, which only moves when a test moves it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new();

    /// <summary>
    /// Series in the collection
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries();

    /// <summary>
    /// Edition in the collection
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Volume in the collection
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Order in the collection
    /// </summary>
    private readonly OrderDto _order = SyncTestData.CreateOrder();

    /// <summary>
    /// Item of the order
    /// </summary>
    private readonly OrderItemDto _item;

    /// <summary>
    /// Scan in the collection
    /// </summary>
    private readonly UnresolvedScanDto _scan = SyncTestData.CreateUnresolvedScan();

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OutboxNoticeTests"/> class
    /// </summary>
    public OutboxNoticeTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        _edition = SyncTestData.CreateEdition(_series);
        _volume = SyncTestData.CreateVolume(_edition);
        _item = SyncTestData.CreateOrderItem(_order.Id, _volume.Id);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store holding the refusals
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Without a refusal nothing is shown
    /// </summary>
    [Fact]
    public void NothingIsShownWithoutRefusal()
    {
        Load(false);

        Assert.Empty(Render<OutboxNotice>().Markup.Trim());
    }

    /// <summary>
    /// A refused change of every kind names the entry and links to its page. If the entry was deleted, which is the usual reason, its name is still
    /// known, but there is no link
    /// </summary>
    /// <param name="isDeleted">Whether all entries were deleted</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RefusalNamesEntry(bool isDeleted)
    {
        Load(isDeleted);

        var volumeTitle = "Series – Volume 1";
        (SyncCommand Command, string Title, string? Href)[] cases = [
                                                                        (SeriesCommands.Delete(_series), "Series", $"series/{_series.Id}"),
                                                                        (SeriesCommands.SetCover(_series, null), "Cover of Series", $"series/{_series.Id}"),
                                                                        (new DeleteEditionCommand
                                                                         {
                                                                             EntityId = _edition.Id,
                                                                             BaseVersion = 1
                                                                         },
                                                                         "Series – Edition",
                                                                         $"series/{_series.Id}"),
                                                                        (VolumeCommands.SetStatus(_volume, VolumeStatus.Ordered), volumeTitle, $"volumes/{_volume.Id}"),
                                                                        (VolumeCommands.MarkReceived(_volume), volumeTitle, $"volumes/{_volume.Id}"),
                                                                        (VolumeCommands.SetCover(_volume, Guid.CreateVersion7()), $"Cover of {volumeTitle}", $"volumes/{_volume.Id}"),
                                                                        (new SetVolumeReadOverrideCommand
                                                                         {
                                                                             EntityId = Guid.CreateVersion7(),
                                                                             BaseVersion = 0,
                                                                             UserId = Guid.CreateVersion7(),
                                                                             VolumeId = _volume.Id,
                                                                             IsRead = true
                                                                         },
                                                                         volumeTitle,
                                                                         $"volumes/{_volume.Id}"),
                                                                        (new DeleteOrderCommand
                                                                         {
                                                                             EntityId = _order.Id,
                                                                             BaseVersion = 1
                                                                         },
                                                                         "Order at Shop",
                                                                         $"orders/{_order.Id}"),
                                                                        (SyncTestData.CreateAddItemCommand(_order.Id, _volume.Id), "Order at Shop", $"orders/{_order.Id}"),
                                                                        (new CancelOrderItemCommand
                                                                         {
                                                                             EntityId = _item.Id,
                                                                             BaseVersion = 1
                                                                         },
                                                                         "Order at Shop",
                                                                         $"orders/{_order.Id}"),
                                                                        (new DismissUnresolvedScanCommand
                                                                         {
                                                                             EntityId = _scan.Id,
                                                                             BaseVersion = 1
                                                                         },
                                                                         $"ISBN {SyncTestData.Isbn}",
                                                                         null)
                                                                    ];

        foreach (var (command, title, href) in cases)
        {
            var refusal = Refuse(command, OutboxRefusalReason.Deleted);
            var entry = Assert.Single(Render<OutboxNotice>().FindAll("li"));

            Assert.Equal((title, isDeleted ? null : href), (entry.QuerySelector(".outbox-notice__title")?.TextContent, entry.QuerySelector("a")?.GetAttribute("href")));
            Assert.Contains(DeletedText, entry.TextContent, StringComparison.Ordinal);

            Store.RemoveRefusals([refusal]);
        }
    }

    /// <summary>
    /// An entry that was never created is named by the refused command that should have created it, as are the entries below it
    /// </summary>
    [Fact]
    public void RefusalNamesEntryThatWasNeverCreated()
    {
        Load(false);

        var commands = SyncTestData.CreateCommandsOfEveryType();
        var series = commands.OfType<CreateSeriesCommand>().Single();
        var edition = commands.OfType<CreateEditionCommand>().Single() with
                                                                       {
                                                                           SeriesId = series.EntityId
                                                                       };
        var volume = commands.OfType<CreateVolumeCommand>().Single() with
                                                                     {
                                                                         EditionId = edition.EntityId,
                                                                         Number = 7,
                                                                         Label = null
                                                                     };
        var volumeOfExistingEdition = volume with
                                             {
                                                 EntityId = Guid.CreateVersion7(),
                                                 EditionId = _edition.Id,
                                                 Number = 8
                                             };

        Refuse(series, OutboxRefusalReason.NotSaved);
        Refuse(edition, OutboxRefusalReason.NotSaved);
        Refuse(volume, OutboxRefusalReason.NotSaved);
        Refuse(volumeOfExistingEdition, OutboxRefusalReason.DuplicateIsbn);
        Refuse(SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(_volume.Id)), OutboxRefusalReason.NotSaved);
        Refuse(commands.OfType<CreateUnresolvedScanCommand>().Single(), OutboxRefusalReason.NotSaved);

        var cut = Render<OutboxNotice>();

        Assert.Equal(["Romaji", "Romaji – Edition", "Romaji – Volume 7", "Series – Volume 8", "Order at Shop", $"ISBN {SyncTestData.Isbn}"],
                     cut.FindAll(".outbox-notice__title").Select(title => title.TextContent));
        Assert.Empty(cut.FindAll("a"));
        Assert.Contains("Another volume already has this ISBN.", cut.FindAll("li")[3].TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// A change that cannot be read is reported without a name
    /// </summary>
    [Fact]
    public void UnreadableChangeIsReported()
    {
        Load(false);

        Store.AddRefusals([
                              new OutboxRefusal
                              {
                                  CommandId = Guid.CreateVersion7(),
                                  Command = null,
                                  Reason = OutboxRefusalReason.NotSaved
                              }
                          ]);

        var entry = Assert.Single(Render<OutboxNotice>().FindAll("li"));

        Assert.Equal("Change", entry.QuerySelector(".outbox-notice__title")?.TextContent);
        Assert.Contains(NotSavedText, entry.TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refused cover names the volume and the reason
    /// </summary>
    /// <param name="reason">Reason</param>
    /// <param name="expected">Start of the expected text</param>
    [Theory]
    [InlineData(OutboxRefusalReason.CoverTooLarge, "The cover was not accepted because the image is larger than 5 MB.")]
    [InlineData(OutboxRefusalReason.CoverUnsupported, "The cover was not accepted because the file is not a JPEG, PNG or WebP image.")]
    [InlineData(OutboxRefusalReason.CoverConflict, "The cover could not be stored. Choose the image again.")]
    [InlineData(OutboxRefusalReason.CoverUnreadable, "The cover was not saved because the image could not be read")]
    public void RefusedCoverNamesVolumeAndReason(OutboxRefusalReason reason, string expected)
    {
        Load(false);
        Refuse(VolumeCommands.SetCover(_volume, Guid.CreateVersion7()), reason);

        var entry = Assert.Single(Render<OutboxNotice>().FindAll("li"));

        Assert.Equal("Cover of Series – Volume 1", entry.QuerySelector("a")?.TextContent);
        Assert.Contains(expected, entry.TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// Several changes of the same entry with the same reason are shown once, and the button removes all of them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SameTextIsShownOnce()
    {
        Load(false);
        Refuse(VolumeCommands.SetStatus(_volume, VolumeStatus.Ordered), OutboxRefusalReason.Deleted);
        Refuse(VolumeCommands.SetStatus(_volume, VolumeStatus.Received), OutboxRefusalReason.Deleted);
        Refuse(VolumeCommands.SetStatus(_volume, VolumeStatus.Received), OutboxRefusalReason.NotSaved);

        var cut = Render<OutboxNotice>();

        Assert.Equal(2, cut.FindAll("li").Count);

        await UnlockAsync(cut);
        await cut.Find("button").ClickAsync();

        Assert.Empty(Store.Refusals);
        cut.WaitForAssertion(() => Assert.Empty(cut.Markup.Trim()));
    }

    /// <summary>
    /// The button is locked for a moment when the notice appears and when an entry is added, because it can appear under the finger. A tap
    /// during the lock removes nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NewEntryLocksButton()
    {
        Load(false);

        var cut = Render<OutboxNotice>();

        Refuse(VolumeCommands.SetStatus(_volume, VolumeStatus.Ordered), OutboxRefusalReason.Deleted);

        cut.WaitForAssertion(() => Assert.True(cut.Find("button").HasAttribute("disabled")));

        await cut.Find("button").ClickAsync();

        Assert.Single(Store.Refusals);

        await UnlockAsync(cut);

        Assert.False(cut.Find("button").HasAttribute("disabled"));

        Refuse(SeriesCommands.Delete(_series), OutboxRefusalReason.NotSaved);

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("li").Count));
        Assert.True(cut.Find("button").HasAttribute("disabled"));

        await UnlockAsync(cut);
        await cut.Find("button").ClickAsync();

        Assert.Empty(Store.Refusals);
    }

    /// <summary>
    /// The notice warns as long as a waiting change is not stored on the device, without a button
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingStorageIsReported()
    {
        using (var device = new ClientInstance(Server, _timeProvider, new DeviceStorage()))
        {
            var collection = new CollectionServerStub(Server);

            collection.Store(_series, _edition, _volume);

            await device.SyncService.PullAsync();

            var cut = device.Render<OutboxNotice>();

            device.Storage.IsFull = true;
            Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

            await device.Dispatcher.DispatchAsync([VolumeCommands.SetStatus(_volume, VolumeStatus.Ordered)]);

            cut.WaitForAssertion(() => Assert.StartsWith("These changes cannot be stored on this device.", cut.Find("[role='alert']").TextContent.Trim(), StringComparison.Ordinal));
            Assert.Empty(cut.FindAll("button"));

            collection.StubCommands(_ => null);
            _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

            cut.WaitForAssertion(() => Assert.Empty(cut.Markup.Trim()));
        }
    }

    /// <summary>
    /// Loads the entries
    /// </summary>
    /// <param name="isDeleted">Whether they are deleted</param>
    private void Load(bool isDeleted)
    {
        Store.ApplyChanges(SyncTestData.CreateChanges(1,
                                                      _series with
                                                              {
                                                                  IsDeleted = isDeleted
                                                              },
                                                      _edition with
                                                               {
                                                                   IsDeleted = isDeleted
                                                               },
                                                      _volume with
                                                              {
                                                                  IsDeleted = isDeleted
                                                              },
                                                      _order with
                                                             {
                                                                 IsDeleted = isDeleted
                                                             },
                                                      _item with
                                                            {
                                                                IsDeleted = isDeleted
                                                            },
                                                      _scan with
                                                            {
                                                                IsDeleted = isDeleted
                                                            }));
    }

    /// <summary>
    /// Adds a refusal
    /// </summary>
    /// <param name="command">Refused command</param>
    /// <param name="reason">Reason</param>
    /// <returns>The refusal</returns>
    private OutboxRefusal Refuse(SyncCommand command, OutboxRefusalReason reason)
    {
        var refusal = new OutboxRefusal
                      {
                          CommandId = Guid.CreateVersion7(),
                          Command = command,
                          Reason = reason
                      };

        Store.AddRefusals([refusal]);

        return refusal;
    }

    /// <summary>
    /// Ends the lock of the button
    /// </summary>
    /// <param name="cut">Rendered notice</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UnlockAsync(IRenderedComponent<OutboxNotice> cut)
    {
        await cut.InvokeAsync(() => _timeProvider.Advance(TimeSpan.FromSeconds(1)));

        cut.WaitForAssertion(() => Assert.False(cut.Find("button").HasAttribute("disabled")));
    }

    #endregion // Methods
}