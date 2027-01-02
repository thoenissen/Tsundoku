using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests the data layer of two clients against the server
/// </summary>
[Trait("Category", "Integration")]
public sealed class ClientSynchronizationTests : SyncApiTestBase
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientSynchronizationTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ClientSynchronizationTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The changes of one client are visible to another user after a pull
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecondClientSeesChangesAfterPull()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);

            Assert.True(await second.SyncService.PullAsync());
            Assert.Empty(second.Store.GetSeries());

            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId);
            var deletedVolume = SyncCommandFactory.CreateVolume(edition.EntityId, 2);

            await DispatchAsync(first, series, edition, volume, deletedVolume);

            Assert.True(await second.SyncService.PullAsync());
            Assert.Equal(2, second.Store.GetVolumes(edition.EntityId).Count);

            await DispatchAsync(first,
                                SyncCommandFactory.SetStatus(volume.EntityId, 1, VolumeStatus.Received),
                                SyncCommandFactory.DeleteVolume(deletedVolume.EntityId));

            Assert.Equal(2, second.Store.GetVolumes(edition.EntityId).Count);
            Assert.True(await second.SyncService.PullAsync());

            var seenSeries = Assert.Single(second.Store.GetSeries());
            var seenEdition = Assert.Single(second.Store.GetEditions(series.EntityId));
            var seenVolume = Assert.Single(second.Store.GetVolumes(edition.EntityId));

            Assert.Equal(series.EntityId, seenSeries.Id);
            Assert.Equal(edition.EntityId, seenEdition.Id);
            Assert.Equal((volume.EntityId, VolumeStatus.Received), (seenVolume.Id, seenVolume.Status));
            Assert.NotNull(seenVolume.ReceivedAt);

            Assert.Equal(first.Store.GetSeries(), second.Store.GetSeries());
            Assert.Equal(first.Store.GetEditions(series.EntityId), second.Store.GetEditions(series.EntityId));
            Assert.Equal(first.Store.GetVolumes(edition.EntityId), second.Store.GetVolumes(edition.EntityId));
        }
    }

    /// <summary>
    /// A volume deleted by one client disappears from another client that tries to change it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangeOfVolumeDeletedByOtherClientIsUndone()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);
            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId);

            await DispatchAsync(first, series, edition, volume);

            Assert.True(await second.SyncService.PullAsync());

            await DispatchAsync(first, SyncCommandFactory.DeleteVolume(volume.EntityId));

            Assert.NotNull(second.Store.FindVolume(volume.EntityId));

            var results = (await second.Dispatcher.DispatchAsync([SyncCommandFactory.SetStatus(volume.EntityId, 1, VolumeStatus.Received)])).Results;

            Assert.NotNull(results);

            var result = Assert.Single(results);

            Assert.Equal((SyncCommandStatus.Rejected, SyncCommandError.Deleted), (result.Status, result.Error));
            Assert.Null(second.Store.FindVolume(volume.EntityId));
            Assert.NotNull(second.Store.FindEdition(edition.EntityId));
        }
    }

    /// <summary>
    /// Five volumes received without a connection are applied in one request after it has returned, with the times of the receipts and not
    /// the one of the upload
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OfflineReceiptsAreAppliedAfterReconnecting()
    {
        using (var connection = new InterruptibleHandler(Client))
        {
            using (var httpClient = connection.CreateClient())
            {
                var client = new SyncTestClient(httpClient);
                var series = SyncCommandFactory.CreateSeries();
                var edition = SyncCommandFactory.CreateEdition(series.EntityId);
                var volumes = Enumerable.Range(1, 5)
                                        .Select(number => SyncCommandFactory.CreateVolume(edition.EntityId, number))
                                        .ToList();

                await DispatchAsync(client, [series, edition, .. volumes]);

                connection.IsInterrupted = true;
                client.Connectivity.OnConnectivityChanged(false);

                foreach (var volume in volumes)
                {
                    var submission = await client.Dispatcher.DispatchAsync([SyncCommandFactory.MarkVolumeReceived(volume.EntityId, 1)]);

                    Assert.Null(submission.Results);
                }

                var receivedAt = volumes.Select(volume => client.Store.FindVolume(volume.EntityId)?.ReceivedAt).ToList();

                Assert.Equal(5, client.Store.WaitingCount);
                Assert.All((await GetChangesAsync()).Volumes, volume => Assert.Equal(VolumeStatus.NotOwned, volume.Status));

                // The server would use a later time if it ignored the one of the commands.
                await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

                var reconnectedAt = DateTimeOffset.UtcNow;

                connection.IsInterrupted = false;
                client.Connectivity.OnConnectivityChanged(true);

                // The pull waits for the commands that the returning connection sends.
                Assert.True(await client.SyncService.PullAsync());
                Assert.Equal(0, client.Store.WaitingCount);

                var stored = (await GetChangesAsync()).Volumes.OrderBy(volume => volume.Number).ToList();

                Assert.All(stored, volume => Assert.Equal((VolumeStatus.Received, 2L), (volume.Status, volume.Version)));
                Assert.All(stored, volume => Assert.True(volume.ReceivedAt < reconnectedAt));
                Assert.All(stored.Zip(receivedAt), entry => Assert.Equal(entry.Second!.Value, entry.First.ReceivedAt!.Value, TimeSpan.FromMilliseconds(1)));
            }
        }
    }

    /// <summary>
    /// The state a client shows for order commands before they are sent equals the state stored by the server, which another client sees as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProjectionMatchesServerForOrders()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);
            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId);

            await DispatchAsync(first, series, edition, volume);

            var laterItem = SyncCommandFactory.OrderItem(volume.EntityId, Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(2)));
            var order = SyncCommandFactory.CreateOrder(laterItem);
            var earlierItem = SyncCommandFactory.AddOrderItem(order.EntityId, volume.EntityId, Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(1)));

            // The first notification is raised before the commands are sent, so it shows the projection.
            CollectionSnapshot? projected = null;

            first.Store.Changed += () => projected ??= new CollectionSnapshot(first.Store);

            await DispatchAsync(first,
                                order,
                                earlierItem,
                                SyncCommandFactory.MarkVolumeReceived(volume.EntityId, 2),
                                SyncCommandFactory.SetStatus(volume.EntityId, 3, VolumeStatus.Ordered),
                                SyncCommandFactory.MarkVolumeReceived(volume.EntityId, 4),
                                SyncCommandFactory.CancelOrderItem(laterItem.Id, 1));

            var stored = new CollectionSnapshot(first.Store);

            Assert.NotNull(projected);
            Assert.Equal(2, stored.OrderItems.Count);
            Assert.Equal(earlierItem.EntityId, Assert.Single(stored.OrderItems, item => item.DeliveredAt != null).Id);
            Assert.Equal(laterItem.Id, Assert.Single(stored.OrderItems, item => item.IsCancelled).Id);
            Assert.Equal(VolumeStatus.Received, Assert.Single(stored.Volumes).Status);

            Assert.Equal(stored.Orders, projected.Orders);
            Assert.Equal(stored.OrderItems.Select(WithoutTime), projected.OrderItems.Select(WithoutTime));
            Assert.Equal(stored.Volumes.Select(WithoutTime), projected.Volumes.Select(WithoutTime));

            Assert.True(await second.SyncService.PullAsync());

            var seen = new CollectionSnapshot(second.Store);

            Assert.Equal(stored.Orders, seen.Orders);
            Assert.Equal(stored.OrderItems, seen.OrderItems);
            Assert.Equal(stored.Volumes, seen.Volumes);
        }
    }

    /// <summary>
    /// The state a client shows for a deleted order before the command is sent equals the state stored by the server, which another client
    /// sees as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProjectionMatchesServerForDeletedOrder()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);
            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var open = SyncCommandFactory.CreateVolume(edition.EntityId);
            var delivered = SyncCommandFactory.CreateVolume(edition.EntityId, 2);
            var orderedElsewhere = SyncCommandFactory.CreateVolume(edition.EntityId, 3);
            var order = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(open.EntityId),
                                                       SyncCommandFactory.OrderItem(delivered.EntityId),
                                                       SyncCommandFactory.OrderItem(orderedElsewhere.EntityId));
            var otherItem = SyncCommandFactory.OrderItem(orderedElsewhere.EntityId);
            var otherOrder = SyncCommandFactory.CreateOrder(otherItem);

            await DispatchAsync(first,
                                series,
                                edition,
                                open,
                                delivered,
                                orderedElsewhere,
                                order,
                                otherOrder,
                                SyncCommandFactory.MarkVolumeReceived(delivered.EntityId, 2));

            Assert.True(await second.SyncService.PullAsync());
            Assert.Equal(4, second.Store.GetOrderItems().Count);

            // The first notification is raised before the command is sent, so it shows the projection.
            CollectionSnapshot? projected = null;

            first.Store.Changed += () => projected ??= new CollectionSnapshot(first.Store);

            await DispatchAsync(first, SyncCommandFactory.DeleteOrder(order.EntityId));

            var stored = new CollectionSnapshot(first.Store);

            Assert.NotNull(projected);
            Assert.Equal(otherOrder.EntityId, Assert.Single(stored.Orders).Id);
            Assert.Equal([VolumeStatus.Wishlist, VolumeStatus.Received, VolumeStatus.Ordered], stored.Volumes.OrderBy(volume => volume.Number).Select(volume => volume.Status));

            Assert.Equal(stored.Orders, projected.Orders);
            Assert.Equal(stored.OrderItems, projected.OrderItems);
            Assert.Equal(stored.Volumes, projected.Volumes);

            Assert.True(await second.SyncService.PullAsync());

            var seen = new CollectionSnapshot(second.Store);

            Assert.Equal(stored.Orders, seen.Orders);
            Assert.Equal(stored.OrderItems, seen.OrderItems);
            Assert.Equal(stored.Volumes, seen.Volumes);

            // The snapshots only contain the items of existing orders, so an item left behind would not be noticed there.
            Assert.All(new[] { first, second }, client => Assert.Equal(otherItem.Id, Assert.Single(client.Store.GetOrderItems()).Id));
        }
    }

    /// <summary>
    /// The manual read states a client shows before the commands are sent equal the ones stored by the server, which another client sees as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProjectionMatchesServerForReadOverrides()
    {
        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);
            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var changed = SyncCommandFactory.CreateVolume(edition.EntityId);
            var setAgain = SyncCommandFactory.CreateVolume(edition.EntityId, 2);
            var removed = SyncCommandFactory.CreateVolume(edition.EntityId, 3);
            var deleted = SyncCommandFactory.CreateVolume(edition.EntityId, 4);

            await DispatchAsync(first, series, edition, changed, setAgain, removed, deleted);

            var userId = first.Store.GetUsers().Single(user => user.DisplayName == "Alice").Id;
            var changedOverride = SyncCommandFactory.SetReadOverride(userId, changed.EntityId, true);
            var replacedOverride = SyncCommandFactory.SetReadOverride(userId, setAgain.EntityId, true);
            var newOverride = SyncCommandFactory.SetReadOverride(userId, setAgain.EntityId, false);
            var removedOverride = SyncCommandFactory.SetReadOverride(userId, removed.EntityId, true);

            // The first notification is raised before the commands are sent, so it shows the projection.
            CollectionSnapshot? projected = null;

            first.Store.Changed += () => projected ??= new CollectionSnapshot(first.Store);

            await DispatchAsync(first,
                                changedOverride,
                                SyncCommandFactory.SetReadOverride(userId, changed.EntityId, false, changedOverride.EntityId, 1),
                                replacedOverride,
                                SyncCommandFactory.SetReadOverride(userId, setAgain.EntityId, null, replacedOverride.EntityId, 1),
                                newOverride,
                                removedOverride,
                                SyncCommandFactory.SetReadOverride(userId, removed.EntityId, null, removedOverride.EntityId, 1),
                                SyncCommandFactory.SetReadOverride(userId, deleted.EntityId, true),
                                SyncCommandFactory.DeleteVolume(deleted.EntityId));

            var stored = new CollectionSnapshot(first.Store);

            Assert.NotNull(projected);
            Assert.Equal(new[] { (changedOverride.EntityId, 2L, false), (newOverride.EntityId, 1L, false) }.Order(),
                         stored.VolumeReadOverrides.Select(readOverride => (readOverride.Id, readOverride.Version, readOverride.IsRead)).Order());

            Assert.Equal(stored.VolumeReadOverrides, projected.VolumeReadOverrides);
            Assert.Equal(stored.Volumes, projected.Volumes);

            Assert.True(await second.SyncService.PullAsync());

            Assert.Equal(stored.VolumeReadOverrides, new CollectionSnapshot(second.Store).VolumeReadOverrides);
        }
    }

    /// <summary>
    /// The unresolved scans a client shows before the commands are sent equal the ones stored by the server, which another client sees as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ProjectionMatchesServerForUnresolvedScans()
    {
        const string isbn = "9783551756367";

        using (var otherHttpClient = await CreateSignedInClientAsync("Bob"))
        {
            var first = new SyncTestClient(Client);
            var second = new SyncTestClient(otherHttpClient);
            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId, isbn: isbn);

            await DispatchAsync(first, series, edition, volume);

            var open = SyncCommandFactory.CreateUnresolvedScan("9783753945811");
            var resolved = SyncCommandFactory.CreateUnresolvedScan(isbn);
            var dismissed = SyncCommandFactory.CreateUnresolvedScan(isbn);

            // The first notification is raised before the commands are sent, so it shows the projection.
            CollectionSnapshot? projected = null;

            first.Store.Changed += () => projected ??= new CollectionSnapshot(first.Store);

            await DispatchAsync(first,
                                open,
                                resolved,
                                dismissed,
                                SyncCommandFactory.ResolveUnresolvedScan(resolved.EntityId, volume.EntityId),
                                SyncCommandFactory.DismissUnresolvedScan(dismissed.EntityId));

            var stored = new CollectionSnapshot(first.Store);

            Assert.NotNull(projected);
            Assert.Equal(open.EntityId, Assert.Single(stored.UnresolvedScans).Id);
            Assert.Equal(stored.UnresolvedScans, projected.UnresolvedScans);
            Assert.Equal(stored.Volumes, projected.Volumes);

            Assert.True(await second.SyncService.PullAsync());

            Assert.Equal(stored.UnresolvedScans, new CollectionSnapshot(second.Store).UnresolvedScans);
        }
    }

    /// <summary>
    /// Replaces the point in time of a delivery, for which client and server use their own clocks, and keeps whether it is set
    /// </summary>
    /// <param name="item">Order item</param>
    /// <returns>The comparable item</returns>
    private static OrderItemDto WithoutTime(OrderItemDto item)
    {
        return item with
                    {
                        DeliveredAt = item.DeliveredAt == null ? null : DateTimeOffset.UnixEpoch
                    };
    }

    /// <summary>
    /// Replaces the point in time of a receipt, for which client and server use their own clocks, and keeps whether it is set
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <returns>The comparable volume</returns>
    private static VolumeDto WithoutTime(VolumeDto volume)
    {
        return volume with
                      {
                          ReceivedAt = volume.ReceivedAt == null ? null : DateTimeOffset.UnixEpoch
                      };
    }

    /// <summary>
    /// Dispatches commands and asserts that all of them are applied without a conflict
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task DispatchAsync(SyncTestClient client, params SyncCommand[] commands)
    {
        var results = (await client.Dispatcher.DispatchAsync(commands)).Results;

        Assert.NotNull(results);
        Assert.All(results, result => Assert.Equal(SyncCommandStatus.Applied, result.Status));
    }

    #endregion // Methods
}