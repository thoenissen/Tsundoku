using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the store pages read from
/// </summary>
public sealed class CollectionStoreTests
{
    #region Fields

    /// <summary>
    /// Store under test
    /// </summary>
    private readonly CollectionStore _store = new();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// The store is empty and not loaded until the first changes arrive, which can be empty as well
    /// </summary>
    [Fact]
    public void StoreIsLoadedByFirstChanges()
    {
        Assert.False(_store.IsLoaded);
        Assert.Empty(_store.GetSeries());

        _store.ApplyChanges(SyncTestData.CreateChanges(0));

        Assert.True(_store.IsLoaded);
        Assert.Empty(_store.GetSeries());
    }

    /// <summary>
    /// A failed load is reported to the pages until changes arrive, and ignored once the collection is loaded
    /// </summary>
    [Fact]
    public void LoadFailureIsReportedUntilChangesArrive()
    {
        var observed = new List<bool>();

        _store.Changed += () => observed.Add(_store.HasLoadFailed);

        Assert.False(_store.HasLoadFailed);

        _store.ReportLoadFailure();

        Assert.True(_store.HasLoadFailed);

        _store.ApplyChanges(SyncTestData.CreateChanges(0));

        Assert.False(_store.HasLoadFailed);

        _store.ReportLoadFailure();

        Assert.False(_store.HasLoadFailed);
        Assert.Equal([true, false], observed);
    }

    /// <summary>
    /// The configured time zone is taken over from every response, also from one without entities, and is known when the pages are notified
    /// </summary>
    [Fact]
    public void TimeZoneIsTakenOver()
    {
        var observed = new List<string?>();

        _store.Changed += () => observed.Add(_store.TimeZone);

        Assert.Null(_store.TimeZone);

        _store.ApplyChanges(SyncTestData.CreateChanges(1, SyncTestData.CreateSeries()));
        _store.ApplyChanges(SyncTestData.CreateChangesInTimeZone("Asia/Tokyo", 1));

        Assert.Equal([SyncTestData.TimeZone, "Asia/Tokyo"], observed);
    }

    /// <summary>
    /// Changes add new entities, replace known ones and move the cursor
    /// </summary>
    [Fact]
    public void ChangesAddAndReplaceEntities()
    {
        var series = SyncTestData.CreateSeries();
        var otherSeries = SyncTestData.CreateSeries(2);
        var edition = SyncTestData.CreateEdition(series);
        var volume = SyncTestData.CreateVolume(edition);
        var order = SyncTestData.CreateOrder();
        var otherOrder = SyncTestData.CreateOrder();
        var item = SyncTestData.CreateOrderItem(order.Id, volume.Id);

        _store.ApplyChanges(SyncTestData.CreateChanges(4, series, otherSeries, edition, volume, order, otherOrder, item));

        Assert.Equal(4, _store.Cursor);
        Assert.Equal([series, otherSeries], _store.GetSeries().OrderBy(entry => entry.AniListMediaId));
        Assert.Equal([edition], _store.GetEditions(series.Id));
        Assert.Empty(_store.GetEditions(otherSeries.Id));
        Assert.Equal([volume], _store.GetVolumes(edition.Id));
        Assert.Equal([edition], _store.GetEditions());
        Assert.Equal([volume], _store.GetVolumes());
        Assert.Equal(new[] { order, otherOrder }.OrderBy(entry => entry.Id), _store.GetOrders().OrderBy(entry => entry.Id));
        Assert.Equal([item], _store.GetOrderItems(order.Id));
        Assert.Equal([item], _store.GetOrderItems());
        Assert.Empty(_store.GetOrderItems(otherOrder.Id));

        var changedSeries = series with
                                   {
                                       Version = 2,
                                       TitleRomaji = "Changed"
                                   };

        var changedOrder = order with
                                 {
                                     Version = 2,
                                     Shop = "Changed"
                                 };

        var changedItem = item with
                               {
                                   Version = 2,
                                   Price = 9.99m
                               };

        _store.ApplyChanges(SyncTestData.CreateChanges(5, changedSeries, changedOrder, changedItem));

        Assert.Equal(5, _store.Cursor);
        Assert.Equal(changedSeries, _store.FindSeries(series.Id));
        Assert.Equal(edition, _store.FindEdition(edition.Id));
        Assert.Equal(volume, _store.FindVolume(volume.Id));
        Assert.Equal(changedOrder, _store.FindOrder(order.Id));
        Assert.Equal(otherOrder, _store.FindOrder(otherOrder.Id));
        Assert.Equal([changedItem], _store.GetOrderItems(order.Id));
    }

    /// <summary>
    /// A volume is found by its ISBN unless it is deleted, and a pending change of the ISBN is regarded
    /// </summary>
    [Fact]
    public void VolumeIsFoundByIsbn()
    {
        const string changedIsbn = "9783770457007";

        var edition = SyncTestData.CreateEdition(SyncTestData.CreateSeries());
        var volume = SyncTestData.CreateVolume(edition, 2, SyncTestData.Isbn);
        var deleted = SyncTestData.CreateVolume(edition, 1, SyncTestData.Isbn) with
                                                                               {
                                                                                   IsDeleted = true
                                                                               };

        _store.ApplyChanges(SyncTestData.CreateChanges(1, edition, deleted, SyncTestData.CreateVolume(edition, 3), volume));

        Assert.Equal(volume, _store.FindVolumeByIsbn(SyncTestData.Isbn));
        Assert.Null(_store.FindVolumeByIsbn(changedIsbn));

        _store.AddPending([
                              new UpdateVolumeCommand
                              {
                                  EntityId = volume.Id,
                                  BaseVersion = volume.Version,
                                  Number = volume.Number,
                                  Isbn = changedIsbn
                              }
                          ],
                          DateTimeOffset.UnixEpoch,
                          null,
                          out _);

        Assert.Null(_store.FindVolumeByIsbn(SyncTestData.Isbn));
        Assert.Equal(volume.Id, _store.FindVolumeByIsbn(changedIsbn)?.Id);
    }

    /// <summary>
    /// The reading progress of all users is added, replaced by a later pull and hidden when it is deleted
    /// </summary>
    [Fact]
    public void ReadingProgressIsAddedReplacedAndHidden()
    {
        var own = SyncTestData.CreateReadingProgress(Guid.CreateVersion7());
        var other = SyncTestData.CreateReadingProgress(Guid.CreateVersion7());

        _store.ApplyChanges(SyncTestData.CreateChanges(1, own, other));

        Assert.Equal(new[] { own, other }.OrderBy(entry => entry.Id), _store.GetReadingProgress().OrderBy(entry => entry.Id));

        var changed = own with
                          {
                              Version = 2,
                              ProgressVolumes = 3
                          };

        var deleted = other with
                            {
                                Version = 2,
                                IsDeleted = true
                            };

        _store.ApplyChanges(SyncTestData.CreateChanges(2, changed, deleted));

        Assert.Equal([changed], _store.GetReadingProgress());
    }

    /// <summary>
    /// Manual read states are added, replaced by a later pull and hidden when they are deleted
    /// </summary>
    [Fact]
    public void ReadOverridesAreAddedReplacedAndHidden()
    {
        var first = SyncTestData.CreateReadOverride(Guid.CreateVersion7(), Guid.CreateVersion7());
        var second = SyncTestData.CreateReadOverride(Guid.CreateVersion7(), Guid.CreateVersion7());

        _store.ApplyChanges(SyncTestData.CreateChanges(1, first, second));

        Assert.Equal(new[] { first, second }.OrderBy(entry => entry.Id), _store.GetVolumeReadOverrides().OrderBy(entry => entry.Id));

        var changed = first with
                            {
                                Version = 2,
                                IsRead = false
                            };

        _store.ApplyChanges(SyncTestData.CreateChanges(2,
                                                       changed,
                                                       second with
                                                              {
                                                                  IsDeleted = true
                                                              }));

        Assert.Equal([changed], _store.GetVolumeReadOverrides());
    }

    /// <summary>
    /// Unresolved scans are only returned while they are open: neither resolved nor dismissed
    /// </summary>
    [Fact]
    public void OnlyOpenUnresolvedScansAreReturned()
    {
        var open = SyncTestData.CreateUnresolvedScan();
        var resolved = SyncTestData.CreateUnresolvedScan();
        var dismissed = SyncTestData.CreateUnresolvedScan();

        _store.ApplyChanges(SyncTestData.CreateChanges(1, open, resolved, dismissed));

        Assert.Equal(3, _store.GetUnresolvedScans().Count);

        _store.ApplyChanges(SyncTestData.CreateChanges(2,
                                                       resolved with
                                                                {
                                                                    Version = 2,
                                                                    ResolvedVolumeId = Guid.CreateVersion7()
                                                                },
                                                       dismissed with
                                                                 {
                                                                     Version = 2,
                                                                     IsDeleted = true
                                                                 }));

        Assert.Equal([open], _store.GetUnresolvedScans());
    }

    /// <summary>
    /// Users are ordered by their creation, replaced by a later pull and hidden when they are deleted
    /// </summary>
    [Fact]
    public void UsersAreOrderedByCreation()
    {
        var first = SyncTestData.CreateUser("Zoe", 1);
        var second = SyncTestData.CreateUser("Alice", 2);
        var third = SyncTestData.CreateUser("Bob", 3);

        _store.ApplyChanges(SyncTestData.CreateChanges(1, third, second, first));

        Assert.Equal([first, second, third], _store.GetUsers());

        var changed = second with
                             {
                                 Version = 2,
                                 AvatarImageId = Guid.CreateVersion7()
                             };

        _store.ApplyChanges(SyncTestData.CreateChanges(2,
                                                       changed,
                                                       third with
                                                             {
                                                                 IsDeleted = true
                                                             }));

        Assert.Equal([first, changed], _store.GetUsers());
    }

    /// <summary>
    /// Deleted entities are neither listed nor found
    /// </summary>
    [Fact]
    public void DeletedEntitiesAreHidden()
    {
        var series = SyncTestData.CreateSeries();
        var edition = SyncTestData.CreateEdition(series);
        var volume = SyncTestData.CreateVolume(edition);
        var order = SyncTestData.CreateOrder();
        var item = SyncTestData.CreateOrderItem(order.Id, volume.Id);

        _store.ApplyChanges(SyncTestData.CreateChanges(3, series, edition, volume, order, item));
        _store.ApplyChanges(SyncTestData.CreateChanges(6,
                                                       series with
                                                              {
                                                                  IsDeleted = true
                                                              },
                                                       edition with
                                                               {
                                                                   IsDeleted = true
                                                               },
                                                       volume with
                                                              {
                                                                  IsDeleted = true
                                                              },
                                                       order with
                                                             {
                                                                 IsDeleted = true
                                                             },
                                                       item with
                                                            {
                                                                IsDeleted = true
                                                            }));

        Assert.Empty(_store.GetSeries());
        Assert.Empty(_store.GetEditions(series.Id));
        Assert.Empty(_store.GetVolumes(edition.Id));
        Assert.Empty(_store.GetEditions());
        Assert.Empty(_store.GetVolumes());
        Assert.Null(_store.FindSeries(series.Id));
        Assert.Null(_store.FindEdition(edition.Id));
        Assert.Null(_store.FindVolume(volume.Id));
        Assert.Empty(_store.GetOrders());
        Assert.Empty(_store.GetOrderItems(order.Id));
        Assert.Empty(_store.GetOrderItems());
        Assert.Null(_store.FindOrder(order.Id));
    }

    /// <summary>
    /// A series is found by its medium on AniList unless it is deleted
    /// </summary>
    [Fact]
    public void SeriesIsFoundByAniListMediaId()
    {
        var series = SyncTestData.CreateSeries();
        var deleted = SyncTestData.CreateSeries(2) with
                                                   {
                                                       IsDeleted = true
                                                   };

        _store.ApplyChanges(SyncTestData.CreateChanges(2, series, deleted));

        Assert.Equal(series, _store.FindSeriesByAniListMediaId(1));
        Assert.Null(_store.FindSeriesByAniListMediaId(2));
        Assert.Null(_store.FindSeriesByAniListMediaId(3));
    }

    /// <summary>
    /// Editions are ordered by their creation, regardless of the order in which they are received
    /// </summary>
    [Fact]
    public void EditionsAreOrderedByCreation()
    {
        var series = SyncTestData.CreateSeries();
        var editions = Enumerable.Range(1, 5)
                                 .Select(day => SyncTestData.CreateEdition(series) with
                                                                                   {
                                                                                       Id = Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(day))
                                                                                   })
                                 .ToList();

        _store.ApplyChanges(SyncTestData.CreateChanges(5, [.. editions.AsEnumerable().Reverse()]));

        Assert.Equal(editions, _store.GetEditions(series.Id));
    }

    /// <summary>
    /// Order items are ordered by their creation, regardless of the order in which they are received
    /// </summary>
    [Fact]
    public void OrderItemsAreOrderedByCreation()
    {
        var order = SyncTestData.CreateOrder();
        var items = Enumerable.Range(1, 5)
                              .Select(day => SyncTestData.CreateOrderItem(order.Id, Guid.CreateVersion7(), Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(day))))
                              .ToList();

        _store.ApplyChanges(SyncTestData.CreateChanges(5, [.. items.AsEnumerable().Reverse()]));

        Assert.Equal(items, _store.GetOrderItems(order.Id));
    }

    /// <summary>
    /// The order items of a volume are found in all orders and ordered by their creation, without deleted ones
    /// </summary>
    [Fact]
    public void OrderItemsOfVolumeAreFound()
    {
        var volumeId = Guid.CreateVersion7();
        var items = Enumerable.Range(1, 3)
                              .Select(day => SyncTestData.CreateOrderItem(SyncTestData.CreateOrder().Id, volumeId, Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(day))))
                              .ToList();
        var deleted = SyncTestData.CreateOrderItem(items[0].OrderId, volumeId) with
                                                                               {
                                                                                   IsDeleted = true
                                                                               };
        var other = SyncTestData.CreateOrderItem(items[0].OrderId, Guid.CreateVersion7());

        _store.ApplyChanges(SyncTestData.CreateChanges(5, [deleted, other, .. items.AsEnumerable().Reverse()]));

        Assert.Equal(items, _store.GetOrderItemsOfVolume(volumeId));
    }

    /// <summary>
    /// Volumes are ordered by their number, not by their text
    /// </summary>
    [Fact]
    public void VolumesAreOrderedByNumber()
    {
        var edition = SyncTestData.CreateEdition(SyncTestData.CreateSeries());

        _store.ApplyChanges(SyncTestData.CreateChanges(4,
                                                       SyncTestData.CreateVolume(edition, 10),
                                                       SyncTestData.CreateVolume(edition, 2.5m),
                                                       SyncTestData.CreateVolume(edition),
                                                       SyncTestData.CreateVolume(edition, 2)));

        Assert.Equal([1m, 2m, 2.5m, 10m], _store.GetVolumes(edition.Id).Select(volume => volume.Number));
    }

    /// <summary>
    /// Pages are notified after the new state is visible, for changes of the server as well as for pending commands
    /// </summary>
    [Fact]
    public void ChangedIsRaisedAfterEveryChange()
    {
        var volume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries()));
        var observed = new List<VolumeStatus?>();

        _store.Changed += () => observed.Add(_store.FindVolume(volume.Id)?.Status);

        _store.ApplyChanges(SyncTestData.CreateChanges(1, volume));

        var command = SyncTestData.CreateStatusCommand(volume, VolumeStatus.Ordered);
        var pending = _store.AddPending([command], DateTimeOffset.UnixEpoch, null, out _);

        _store.Complete(pending,
                        [
                            new SyncCommandResult
                            {
                                CommandId = command.CommandId,
                                Status = SyncCommandStatus.Rejected,
                                Error = SyncCommandError.Deleted
                            }
                        ]);

        Assert.Equal([VolumeStatus.NotOwned, VolumeStatus.Ordered, VolumeStatus.NotOwned], observed);
    }

    /// <summary>
    /// Changes of the server replace acknowledged commands, whereas commands without a result stay on top of them
    /// </summary>
    [Fact]
    public void ChangesReplaceAcknowledgedCommandsOnly()
    {
        var edition = SyncTestData.CreateEdition(SyncTestData.CreateSeries());
        var acknowledged = SyncTestData.CreateVolume(edition);
        var unanswered = SyncTestData.CreateVolume(edition, 2);

        _store.ApplyChanges(SyncTestData.CreateChanges(2, acknowledged, unanswered));

        var command = SyncTestData.CreateStatusCommand(acknowledged, VolumeStatus.Ordered);
        var pending = _store.AddPending([command], DateTimeOffset.UnixEpoch, null, out _);

        _store.AddPending([SyncTestData.CreateStatusCommand(unanswered, VolumeStatus.Ordered)], DateTimeOffset.UnixEpoch, null, out _);
        _store.Complete(pending,
                        [
                            new SyncCommandResult
                            {
                                CommandId = command.CommandId,
                                Status = SyncCommandStatus.Applied
                            }
                        ]);

        Assert.Equal(VolumeStatus.Ordered, _store.FindVolume(acknowledged.Id)?.Status);

        _store.ApplyChanges(SyncTestData.CreateChanges(4,
                                                       acknowledged with
                                                                    {
                                                                        Version = 3,
                                                                        Status = VolumeStatus.Wishlist
                                                                    }));

        Assert.Equal(VolumeStatus.Wishlist, _store.FindVolume(acknowledged.Id)?.Status);
        Assert.Equal(VolumeStatus.Ordered, _store.FindVolume(unanswered.Id)?.Status);
    }

    /// <summary>
    /// A complete collection replaces the entities and the cursor, also by a lower one, whereas changes are merged
    /// </summary>
    [Fact]
    public void CompleteCollectionReplacesEntities()
    {
        var series = SyncTestData.CreateSeries();
        var removed = SyncTestData.CreateSeries(2);
        var edition = SyncTestData.CreateEdition(series);

        _store.ApplyChanges(SyncTestData.CreateChanges(8, series, edition));
        _store.ApplyChanges(SyncTestData.CreateChanges(9, removed));

        Assert.Equal(2, _store.GetSeries().Count);
        Assert.Equal((9, SyncTestData.DatabaseId), (_store.Cursor, _store.DatabaseId));

        var restored = SyncTestData.CreateCompleteChanges(3, series) with
                                                                     {
                                                                         DatabaseId = "restored"
                                                                     };

        _store.ApplyChanges(restored);

        Assert.Equal([series], _store.GetSeries());
        Assert.Empty(_store.GetEditions());
        Assert.Equal((3, "restored"), (_store.Cursor, _store.DatabaseId));
    }

    /// <summary>
    /// Commands without a result stay visible on top of a complete collection
    /// </summary>
    [Fact]
    public void CompleteCollectionKeepsPendingCommands()
    {
        var volume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries()));

        _store.ApplyChanges(SyncTestData.CreateChanges(8, volume));
        _store.AddPending([SyncTestData.CreateStatusCommand(volume, VolumeStatus.Ordered)], DateTimeOffset.UnixEpoch, null, out _);
        _store.ApplyChanges(SyncTestData.CreateCompleteChanges(3, volume));

        Assert.Equal(VolumeStatus.Ordered, _store.FindVolume(volume.Id)?.Status);
    }

    #endregion // Methods
}