using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests how commands couple the orders with the status of the volumes on the server
/// </summary>
[Trait("Category", "Integration")]
public sealed class OrderCommandApiTests : SyncApiTestBase
{
    #region Fields

    /// <summary>
    /// Identifiers of the items; an item with a smaller index was added earlier
    /// </summary>
    private readonly List<Guid> _itemIds = Enumerable.Range(0, 5)
                                                     .Select(day => Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(day)))
                                                     .ToList();

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderCommandApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public OrderCommandApiTests(PostgreSqlFixture database)
        : base(database)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creating an order with volumes of several series and adding an item set every volume to ordered
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderingSetsVolumesToOrdered()
    {
        var volumes = await CreateVolumesAsync();
        var create = SyncCommandFactory.CreateOrder(volumes.Take(3).Select(id => SyncCommandFactory.OrderItem(id)).ToArray());
        var add = SyncCommandFactory.AddOrderItem(create.EntityId, volumes[3]);

        await ApplyAsync(create);

        Assert.Equal([VolumeStatus.Ordered, VolumeStatus.Ordered, VolumeStatus.Ordered, VolumeStatus.NotOwned], await GetStatusesAsync(volumes));

        await ApplyAsync(add);

        Assert.Equal(Enumerable.Repeat(VolumeStatus.Ordered, 4), await GetStatusesAsync(volumes));

        var changes = await GetChangesAsync();

        Assert.All(changes.Volumes, volume => Assert.Equal(2, volume.Version));
        Assert.Equal(create.EntityId, Assert.Single(changes.Orders).Id);
        Assert.Equal(create.Items
                           .Select(item => CreateItemDto(create.EntityId, item.VolumeId, item.Id))
                           .Append(CreateItemDto(create.EntityId, add.VolumeId, add.EntityId))
                           .OrderBy(item => item.Id),
                     changes.OrderItems.OrderBy(item => item.Id));
    }

    /// <summary>
    /// If one volume of a new order is unknown, deleted or already received, the order is rejected as a whole
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderWithUnavailableVolumeIsRejected()
    {
        var volumes = await CreateVolumesAsync();
        var valid = SyncCommandFactory.OrderItem(volumes[0]);

        await MakeUnavailableAsync(volumes);

        await AssertNoEffectAsync(SyncCommandError.NotFound, SyncCommandFactory.CreateOrder(valid, SyncCommandFactory.OrderItem(Guid.CreateVersion7())));
        await AssertNoEffectAsync(SyncCommandError.Deleted, SyncCommandFactory.CreateOrder(valid, SyncCommandFactory.OrderItem(volumes[1])));
        await AssertNoEffectAsync(SyncCommandError.VolumeReceived, SyncCommandFactory.CreateOrder(valid, SyncCommandFactory.OrderItem(volumes[2])));
    }

    /// <summary>
    /// An unknown, deleted or already received volume cannot be added to an order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddingUnavailableVolumeIsRejected()
    {
        var volumes = await CreateVolumesAsync();
        var orderId = await OrderAsync(volumes[0], GetItemId(1));

        await MakeUnavailableAsync(volumes);

        await AssertNoEffectAsync(SyncCommandError.NotFound, SyncCommandFactory.AddOrderItem(orderId, Guid.CreateVersion7()));
        await AssertNoEffectAsync(SyncCommandError.Deleted, SyncCommandFactory.AddOrderItem(orderId, volumes[1]));
        await AssertNoEffectAsync(SyncCommandError.VolumeReceived, SyncCommandFactory.AddOrderItem(orderId, volumes[2]));

        var received = await GetVolumeAsync(volumes[2]);

        Assert.Equal(VolumeStatus.Received, received.Status);
        Assert.NotNull(received.ReceivedAt);
    }

    /// <summary>
    /// A volume cannot be added to an unknown order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddingToUnknownOrderIsRejected()
    {
        var volumes = await CreateVolumesAsync();

        await AssertNoEffectAsync(SyncCommandError.NotFound, SyncCommandFactory.AddOrderItem(Guid.CreateVersion7(), volumes[0]));
    }

    /// <summary>
    /// An order or item with the identifier of an existing one, possibly a deleted one, is not created and does not change the volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ExistingIdIsRejected()
    {
        var volumes = await CreateVolumesAsync();
        var existingId = GetItemId(1);
        var deletedId = GetItemId(2);
        var orderId = await OrderAsync(volumes[0], existingId);

        await OrderAsync(volumes[1], deletedId);
        await ApplyAsync(SyncCommandFactory.DeleteVolume(volumes[1], 2));

        await AssertNoEffectAsync(SyncCommandError.AlreadyExists,
                                  SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volumes[2])) with
                                                                                                           {
                                                                                                               EntityId = orderId
                                                                                                           });

        foreach (var itemId in new[] { existingId, deletedId })
        {
            await AssertNoEffectAsync(SyncCommandError.AlreadyExists, SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volumes[3]), SyncCommandFactory.OrderItem(volumes[2], itemId)));
            await AssertNoEffectAsync(SyncCommandError.AlreadyExists, SyncCommandFactory.AddOrderItem(orderId, volumes[2], itemId));
        }
    }

    /// <summary>
    /// Receiving a volume delivers its open item at the same point in time and leaves a cancelled one untouched
    /// </summary>
    /// <param name="isStatusCommand">Whether the volume is received by changing its status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReceivingDeliversOpenItem(bool isStatusCommand)
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var cancelledId = GetItemId(1);
        var openId = GetItemId(2);

        await OrderAsync(volumeId, cancelledId);
        await CancelAsync(cancelledId);
        await OrderAsync(volumeId, openId);

        var cancelled = await GetItemAsync(cancelledId);
        var open = await GetItemAsync(openId);
        var ordered = await GetVolumeAsync(volumeId);

        await ReceiveAsync(volumeId, isStatusCommand);

        var received = await GetVolumeAsync(volumeId);

        Assert.NotNull(received.ReceivedAt);
        Assert.Equal(ordered with
                             {
                                 Version = ordered.Version + 1,
                                 Status = VolumeStatus.Received,
                                 ReceivedAt = received.ReceivedAt
                             },
                     received);
        Assert.Equal(open with
                          {
                              Version = 2,
                              DeliveredAt = received.ReceivedAt
                          },
                     await GetItemAsync(openId));
        Assert.Equal(cancelled, await GetItemAsync(cancelledId));
    }

    /// <summary>
    /// A volume can be received without an order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeIsReceivedWithoutOrder()
    {
        var volumeId = (await CreateVolumesAsync())[0];

        await ReceiveAsync(volumeId, false);

        var received = await GetVolumeAsync(volumeId);

        Assert.NotNull(received.ReceivedAt);
        Assert.Equal((2, VolumeStatus.Received), (received.Version, received.Status));
    }

    /// <summary>
    /// Of several open items, receiving the volume delivers the one that was added first
    /// </summary>
    /// <param name="isStatusCommand">Whether the volume is received by changing its status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReceivingDeliversOnlyFirstOpenItem(bool isStatusCommand)
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var firstId = GetItemId(1);
        var secondId = GetItemId(2);

        await OrderAsync(volumeId, secondId);
        await OrderAsync(volumeId, firstId);

        var second = await GetItemAsync(secondId);

        await ReceiveAsync(volumeId, isStatusCommand);

        var received = await GetVolumeAsync(volumeId);

        Assert.NotNull(received.ReceivedAt);
        Assert.Equal(received.ReceivedAt, (await GetItemAsync(firstId)).DeliveredAt);
        Assert.Equal(second, await GetItemAsync(secondId));
    }

    /// <summary>
    /// Receiving a received volume again neither delivers a further item nor changes the point in time
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReceivingAgainChangesNothing()
    {
        var volumeId = (await CreateVolumesAsync())[0];

        await OrderAsync(volumeId, GetItemId(2));
        await OrderAsync(volumeId, GetItemId(1));
        await ReceiveAsync(volumeId, false);

        await AssertUnchangedAsync(await CreateReceiveCommandAsync(volumeId, false));
        await AssertUnchangedAsync(await CreateReceiveCommandAsync(volumeId, true));
    }

    /// <summary>
    /// Changing a received volume back to ordered reopens the item completed by this receipt only, which the next receipt delivers again
    /// </summary>
    /// <param name="earlierDay">Day that determines the identifier of the item delivered first</param>
    /// <param name="laterDay">Day that determines the identifier of the item delivered later</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public async Task UndoingReceiptReopensItem(int earlierDay, int laterDay)
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var earlierId = GetItemId(earlierDay);
        var laterId = GetItemId(laterDay);

        await OrderAsync(volumeId, earlierId);
        await ReceiveAsync(volumeId, false);
        await SetStatusAsync(volumeId, VolumeStatus.Wishlist);
        await OrderAsync(volumeId, laterId);

        var earlier = await GetItemAsync(earlierId);

        await ReceiveAsync(volumeId, false);

        var firstReceipt = (await GetVolumeAsync(volumeId)).ReceivedAt;

        Assert.NotNull(earlier.DeliveredAt);
        Assert.NotEqual(earlier.DeliveredAt, firstReceipt);
        Assert.Equal(firstReceipt, (await GetItemAsync(laterId)).DeliveredAt);

        await SetStatusAsync(volumeId, VolumeStatus.Ordered);

        Assert.Null((await GetVolumeAsync(volumeId)).ReceivedAt);
        Assert.Null((await GetItemAsync(laterId)).DeliveredAt);
        Assert.Equal(earlier, await GetItemAsync(earlierId));

        await ReceiveAsync(volumeId, false);

        var secondReceipt = (await GetVolumeAsync(volumeId)).ReceivedAt;

        Assert.NotNull(secondReceipt);
        Assert.NotEqual(firstReceipt, secondReceipt);
        Assert.Equal(secondReceipt, (await GetItemAsync(laterId)).DeliveredAt);
        Assert.Equal(earlier, await GetItemAsync(earlierId));
    }

    /// <summary>
    /// A volume that was on the wishlist despite its open item gets this status back after the status ordered has reopened the item. Both
    /// commands are sent in one request, so the second one is based on the version that results from the first one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndoingReceiptOfWishlistVolumeReopensItem()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);

        await OrderAsync(volumeId, itemId);
        await SetStatusAsync(volumeId, VolumeStatus.Wishlist);
        await ReceiveAsync(volumeId, false);

        var version = (await GetVolumeAsync(volumeId)).Version;

        Assert.NotNull((await GetItemAsync(itemId)).DeliveredAt);

        await ApplyAsync(SyncCommandFactory.SetStatus(volumeId, version, VolumeStatus.Ordered),
                         SyncCommandFactory.SetStatus(volumeId, version + 1, VolumeStatus.Wishlist));

        var volume = await GetVolumeAsync(volumeId);

        Assert.Equal((version + 2, VolumeStatus.Wishlist, null), (volume.Version, volume.Status, volume.ReceivedAt));
        Assert.Null((await GetItemAsync(itemId)).DeliveredAt);
    }

    /// <summary>
    /// No other manual status change opens, delivers or cancels an item
    /// </summary>
    /// <param name="status">Status set by hand</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(VolumeStatus.NotOwned)]
    [InlineData(VolumeStatus.Wishlist)]
    public async Task OtherStatusChangesKeepItems(VolumeStatus status)
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);

        await OrderAsync(volumeId, itemId);

        var open = await GetItemAsync(itemId);

        await SetStatusAsync(volumeId, status);

        Assert.Equal(open, await GetItemAsync(itemId));

        await ReceiveAsync(volumeId, true);

        var delivered = await GetItemAsync(itemId);

        Assert.NotNull(delivered.DeliveredAt);

        await SetStatusAsync(volumeId, status);

        Assert.Equal(delivered, await GetItemAsync(itemId));

        await SetStatusAsync(volumeId, VolumeStatus.Ordered);

        Assert.Equal(delivered, await GetItemAsync(itemId));
    }

    /// <summary>
    /// Cancelling the only open item puts the volume back on the wishlist
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellingResetsVolumeToWishlist()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);

        await OrderAsync(volumeId, itemId);

        var item = await GetItemAsync(itemId);
        var ordered = await GetVolumeAsync(volumeId);

        await CancelAsync(itemId);

        Assert.Equal(item with
                          {
                              Version = 2,
                              IsCancelled = true
                          },
                     await GetItemAsync(itemId));
        Assert.Equal(ordered with
                             {
                                 Version = 3,
                                 Status = VolumeStatus.Wishlist
                             },
                     await GetVolumeAsync(volumeId));
    }

    /// <summary>
    /// The volume stays ordered while another item is open
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellingKeepsVolumeWithOtherOpenItem()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);

        await OrderAsync(volumeId, itemId);
        await OrderAsync(volumeId, GetItemId(2));

        var ordered = await GetVolumeAsync(volumeId);

        await CancelAsync(itemId);

        Assert.Equal(VolumeStatus.Ordered, ordered.Status);
        Assert.Equal(ordered, await GetVolumeAsync(volumeId));
        Assert.True((await GetItemAsync(itemId)).IsCancelled);

        await CancelAsync(GetItemId(2));

        Assert.Equal(VolumeStatus.Wishlist, (await GetVolumeAsync(volumeId)).Status);
    }

    /// <summary>
    /// Cancelling the item left open by a receipt keeps the volume received
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellingKeepsReceivedVolume()
    {
        var volumeId = (await CreateVolumesAsync())[0];

        await OrderAsync(volumeId, GetItemId(2));
        await OrderAsync(volumeId, GetItemId(1));
        await ReceiveAsync(volumeId, false);

        var received = await GetVolumeAsync(volumeId);

        await CancelAsync(GetItemId(2));

        Assert.Equal(VolumeStatus.Received, received.Status);
        Assert.NotNull(received.ReceivedAt);
        Assert.Equal(received, await GetVolumeAsync(volumeId));
        Assert.True((await GetItemAsync(GetItemId(2))).IsCancelled);
    }

    /// <summary>
    /// Cancelling an item keeps a status other than ordered that was set by hand
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellingKeepsManualStatus()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);

        await OrderAsync(volumeId, itemId);
        await SetStatusAsync(volumeId, VolumeStatus.NotOwned);

        var volume = await GetVolumeAsync(volumeId);

        await CancelAsync(itemId);

        Assert.Equal(VolumeStatus.NotOwned, volume.Status);
        Assert.Equal(volume, await GetVolumeAsync(volumeId));
        Assert.True((await GetItemAsync(itemId)).IsCancelled);
    }

    /// <summary>
    /// Cancelling a cancelled item does not touch a volume whose status was changed since
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellingAgainKeepsNewStatus()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);

        await OrderAsync(volumeId, itemId);
        await CancelAsync(itemId);
        await SetStatusAsync(volumeId, VolumeStatus.Ordered);

        await AssertUnchangedAsync(await CreateCancelCommandAsync(itemId));
    }

    /// <summary>
    /// A delivered item cannot be cancelled until the receipt is undone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeliveredItemCannotBeCancelled()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);

        await OrderAsync(volumeId, itemId);
        await ReceiveAsync(volumeId, false);

        await AssertNoEffectAsync(SyncCommandError.OrderItemDelivered, await CreateCancelCommandAsync(itemId));

        await SetStatusAsync(volumeId, VolumeStatus.Ordered);
        await CancelAsync(itemId);

        var volume = await GetVolumeAsync(volumeId);

        Assert.True((await GetItemAsync(itemId)).IsCancelled);
        Assert.Equal((VolumeStatus.Wishlist, null), (volume.Status, volume.ReceivedAt));
    }

    /// <summary>
    /// Deleting a volume, alone or with its edition or series, deletes its items in every state, but neither the order nor other items
    /// </summary>
    /// <param name="type">Type of the deleting command</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(nameof(DeleteVolumeCommand))]
    [InlineData(nameof(DeleteEditionCommand))]
    [InlineData(nameof(DeleteSeriesCommand))]
    public async Task DeletingVolumeDeletesOrderItems(string type)
    {
        var volumes = await CreateVolumesAsync();
        var volumeId = volumes[0];
        var otherVolumeId = volumes[1];
        var deliveredId = GetItemId(1);
        var cancelledId = GetItemId(2);
        var openId = GetItemId(3);
        var otherId = GetItemId(4);

        await OrderAsync(volumeId, deliveredId);
        await ReceiveAsync(volumeId, false);
        await SetStatusAsync(volumeId, VolumeStatus.Wishlist);
        await OrderAsync(volumeId, cancelledId);
        await CancelAsync(cancelledId);
        await OrderAsync(volumeId, openId);
        await OrderAsync(otherVolumeId, otherId);

        var before = await GetChangesAsync();

        await ApplyAsync(await CreateDeleteCommandAsync(type, volumeId));

        foreach (var item in before.OrderItems.Where(item => item.Id != otherId))
        {
            Assert.Equal(item with
                              {
                                  Version = item.Version + 1,
                                  IsDeleted = true
                              },
                         await GetItemAsync(item.Id));
        }

        Assert.Equal(before.OrderItems.Single(item => item.Id == otherId), await GetItemAsync(otherId));
        Assert.Equal(before.Orders, (await GetChangesAsync()).Orders);

        await AssertNoEffectAsync(SyncCommandError.Deleted, SyncCommandFactory.UpdateOrderItem(openId, 1));
        await AssertNoEffectAsync(SyncCommandError.Deleted, SyncCommandFactory.CancelOrderItem(openId, 1));
    }

    /// <summary>
    /// Deleting an order deletes its items in every state, which the change feed returns, but neither another order nor the items of it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingOrderDeletesItems()
    {
        var volumes = await CreateVolumesAsync();
        var create = SyncCommandFactory.CreateOrder(volumes.Take(3)
                                                           .Select((volumeId, index) => SyncCommandFactory.OrderItem(volumeId, GetItemId(index)))
                                                           .ToArray());

        await ApplyAsync(create);
        await ReceiveAsync(volumes[1], false);
        await CancelAsync(GetItemId(2));

        var otherId = await OrderAsync(volumes[3], GetItemId(3));
        var before = await GetChangesAsync();

        await ApplyAsync(SyncCommandFactory.DeleteOrder(create.EntityId));

        var changes = await GetChangesAsync(before.Cursor);

        Assert.Equal(before.Orders.Single(order => order.Id == create.EntityId) with
                                                                                {
                                                                                    Version = 2,
                                                                                    IsDeleted = true
                                                                                },
                     Assert.Single(changes.Orders));
        Assert.Equal(before.OrderItems
                           .Where(item => item.OrderId == create.EntityId)
                           .OrderBy(item => item.Id)
                           .Select(item => item with
                                                {
                                                    Version = item.Version + 1,
                                                    IsDeleted = true
                                                }),
                     changes.OrderItems.OrderBy(item => item.Id));
        Assert.Equal(3, changes.OrderItems.Count);
        Assert.Equal(volumes[0], Assert.Single(changes.Volumes).Id);

        var after = await GetChangesAsync();

        Assert.False(after.Orders.Single(order => order.Id == otherId).IsDeleted);
        Assert.False(after.OrderItems.Single(item => item.OrderId == otherId).IsDeleted);
    }

    /// <summary>
    /// Deleting an order puts the volume of an open item back on the wishlist, which changes the volume once, however many of the items are open
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingOrderResetsVolumesToWishlist()
    {
        var volumes = await CreateVolumesAsync();
        var create = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volumes[0]),
                                                    SyncCommandFactory.OrderItem(volumes[1]),
                                                    SyncCommandFactory.OrderItem(volumes[1]));

        await ApplyAsync(create);

        foreach (var volumeId in volumes.Take(2))
        {
            Assert.Equal((2, VolumeStatus.Ordered), await GetVersionAndStatusAsync(volumeId));
        }

        await ApplyAsync(SyncCommandFactory.DeleteOrder(create.EntityId));

        foreach (var volumeId in volumes.Take(2))
        {
            Assert.Equal((3, VolumeStatus.Wishlist), await GetVersionAndStatusAsync(volumeId));
        }
    }

    /// <summary>
    /// A volume with an open item in another order stays ordered until that order is deleted as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingOrderKeepsVolumeWithOpenItemInOtherOrder()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var orderId = await OrderAsync(volumeId, GetItemId(1));
        var otherId = await OrderAsync(volumeId, GetItemId(2));
        var ordered = await GetVolumeAsync(volumeId);

        await ApplyAsync(SyncCommandFactory.DeleteOrder(orderId));

        Assert.Equal(VolumeStatus.Ordered, ordered.Status);
        Assert.Equal(ordered, await GetVolumeAsync(volumeId));

        await ApplyAsync(SyncCommandFactory.DeleteOrder(otherId));

        Assert.Equal(VolumeStatus.Wishlist, (await GetVolumeAsync(volumeId)).Status);
    }

    /// <summary>
    /// A received volume stays received with its date, even if a further item of it is still open
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingOrderKeepsReceivedVolume()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var create = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volumeId), SyncCommandFactory.OrderItem(volumeId));

        await ApplyAsync(create);
        await ReceiveAsync(volumeId, false);

        var received = await GetVolumeAsync(volumeId);

        await ApplyAsync(SyncCommandFactory.DeleteOrder(create.EntityId));

        Assert.Equal(VolumeStatus.Received, received.Status);
        Assert.NotNull(received.ReceivedAt);
        Assert.Equal(received, await GetVolumeAsync(volumeId));
    }

    /// <summary>
    /// Deleting an order keeps a status that was set by hand: one other than ordered for an open item, and any for a cancelled item
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingOrderKeepsManualStatus()
    {
        var volumes = await CreateVolumesAsync();
        var create = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volumes[0], GetItemId(1)), SyncCommandFactory.OrderItem(volumes[1], GetItemId(2)));

        await ApplyAsync(create);
        await SetStatusAsync(volumes[0], VolumeStatus.NotOwned);
        await CancelAsync(GetItemId(2));
        await SetStatusAsync(volumes[1], VolumeStatus.Ordered);

        var before = await GetChangesAsync();

        await ApplyAsync(SyncCommandFactory.DeleteOrder(create.EntityId));

        Assert.Equal([VolumeStatus.NotOwned, VolumeStatus.Ordered], await GetStatusesAsync(volumes.Take(2).ToList()));
        Assert.Equal(before.Volumes, (await GetChangesAsync()).Volumes);
    }

    /// <summary>
    /// An order that was changed since the user has seen it is deleted nevertheless, which is reported as a conflict
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletingChangedOrderIsConflict()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var orderId = await OrderAsync(volumeId, GetItemId(1));

        await ApplyAsync(SyncCommandFactory.UpdateOrder(orderId, 1));

        var result = Assert.Single(await SendAsync(SyncCommandFactory.DeleteOrder(orderId)));
        var order = Assert.Single((await GetChangesAsync()).Orders);

        Assert.Equal((SyncCommandStatus.Conflict, null), (result.Status, result.Error));
        Assert.Equal((3, true), (order.Version, order.IsDeleted));
        Assert.True((await GetItemAsync(GetItemId(1))).IsDeleted);
        Assert.Equal(VolumeStatus.Wishlist, (await GetVolumeAsync(volumeId)).Status);
    }

    /// <summary>
    /// A volume cannot be added to a deleted order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddingToDeletedOrderIsRejected()
    {
        var volumes = await CreateVolumesAsync();
        var orderId = await OrderAsync(volumes[0], GetItemId(1));

        await ApplyAsync(SyncCommandFactory.DeleteOrder(orderId));

        await AssertNoEffectAsync(SyncCommandError.Deleted, SyncCommandFactory.AddOrderItem(orderId, volumes[1]));
    }

    /// <summary>
    /// Updates replace every editable value, also of a delivered item, and can remove optional ones
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UpdatingReplacesEveryValue()
    {
        var volumeId = (await CreateVolumesAsync())[0];
        var itemId = GetItemId(1);
        var create = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volumeId, itemId) with
                                                                                                   {
                                                                                                       Price = 12.99m,
                                                                                                       ExpectedDeliveryDate = new DateOnly(2026, 12, 15)
                                                                                                   }) with
                                                                                                      {
                                                                                                          Url = "https://example.com/orders/1",
                                                                                                          OrderNumber = "A-1"
                                                                                                      };

        await ApplyAsync(create);

        var order = new OrderDto
                    {
                        Id = create.EntityId,
                        Version = 1,
                        Shop = "Shop",
                        OrderDate = new DateOnly(2026, 12, 1),
                        Url = "https://example.com/orders/1",
                        OrderNumber = "A-1"
                    };

        Assert.Equal(order, Assert.Single((await GetChangesAsync()).Orders));

        await ReceiveAsync(volumeId, false);

        var item = await GetItemAsync(itemId);

        Assert.Equal((create.EntityId, volumeId), (item.OrderId, item.VolumeId));
        Assert.Equal((12.99m, new DateOnly(2026, 12, 15)), (item.Price, item.ExpectedDeliveryDate));
        Assert.NotNull(item.DeliveredAt);

        await ApplyAsync(SyncCommandFactory.UpdateOrder(order.Id, 1, "https://example.com/orders/2", "A-2"));
        await ApplyAsync(SyncCommandFactory.UpdateOrderItem(itemId, 2, 9.99m, new DateOnly(2026, 12, 20)));

        order = order with
                      {
                          Version = 2,
                          Shop = "Changed shop",
                          OrderDate = new DateOnly(2026, 12, 2),
                          Url = "https://example.com/orders/2",
                          OrderNumber = "A-2"
                      };
        item = item with
                    {
                        Version = 3,
                        Price = 9.99m,
                        ExpectedDeliveryDate = new DateOnly(2026, 12, 20)
                    };

        Assert.Equal(order, Assert.Single((await GetChangesAsync()).Orders));
        Assert.Equal(item, await GetItemAsync(itemId));

        await ApplyAsync(SyncCommandFactory.UpdateOrder(order.Id, 2));
        await ApplyAsync(SyncCommandFactory.UpdateOrderItem(itemId, 3));

        Assert.Equal(order with
                           {
                               Version = 3,
                               Url = null,
                               OrderNumber = null
                           },
                     Assert.Single((await GetChangesAsync()).Orders));
        Assert.Equal(item with
                          {
                              Version = 4,
                              Price = null,
                              ExpectedDeliveryDate = null
                          },
                     await GetItemAsync(itemId));
    }

    /// <summary>
    /// Creates an open item without optional values
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="id">Identifier of the item</param>
    /// <returns>The item</returns>
    private static OrderItemDto CreateItemDto(Guid orderId, Guid volumeId, Guid id)
    {
        return new OrderItemDto
               {
                   Id = id,
                   Version = 1,
                   OrderId = orderId,
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Gets the identifier of an item. A smaller day means that the item was added earlier
    /// </summary>
    /// <param name="day">Day</param>
    /// <returns>The identifier, which is the same for every call with the same day</returns>
    private Guid GetItemId(int day)
    {
        return _itemIds[day];
    }

    /// <summary>
    /// Creates four volumes, each of another series
    /// </summary>
    /// <returns>The identifiers of the volumes</returns>
    private async Task<IReadOnlyList<Guid>> CreateVolumesAsync()
    {
        var volumeIds = new List<Guid>();

        for (var index = 1; index <= 4; index++)
        {
            var series = SyncCommandFactory.CreateSeries(index);
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId);

            await ApplyAsync(series, edition, volume);

            volumeIds.Add(volume.EntityId);
        }

        return volumeIds;
    }

    /// <summary>
    /// Deletes the second volume and receives the third
    /// </summary>
    /// <param name="volumeIds">Identifiers of the volumes</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task MakeUnavailableAsync(IReadOnlyList<Guid> volumeIds)
    {
        await ApplyAsync(SyncCommandFactory.DeleteVolume(volumeIds[1]));
        await ReceiveAsync(volumeIds[2], false);
    }

    /// <summary>
    /// Creates an order with one item
    /// </summary>
    /// <param name="volumeId">Identifier of the ordered volume</param>
    /// <param name="itemId">Identifier of the item</param>
    /// <returns>The identifier of the order</returns>
    private async Task<Guid> OrderAsync(Guid volumeId, Guid itemId)
    {
        var command = SyncCommandFactory.CreateOrder(SyncCommandFactory.OrderItem(volumeId, itemId));

        await ApplyAsync(command);

        return command.EntityId;
    }

    /// <summary>
    /// Creates a command that receives a volume in its current version
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="isStatusCommand">Whether the command changes the status</param>
    /// <returns>The command</returns>
    private async Task<SyncCommand> CreateReceiveCommandAsync(Guid volumeId, bool isStatusCommand)
    {
        var version = (await GetVolumeAsync(volumeId)).Version;

        return isStatusCommand
                   ? SyncCommandFactory.SetStatus(volumeId, version, VolumeStatus.Received)
                   : SyncCommandFactory.MarkVolumeReceived(volumeId, version);
    }

    /// <summary>
    /// Creates a command that cancels an item in its current version
    /// </summary>
    /// <param name="itemId">Identifier of the item</param>
    /// <returns>The command</returns>
    private async Task<SyncCommand> CreateCancelCommandAsync(Guid itemId)
    {
        return SyncCommandFactory.CancelOrderItem(itemId, (await GetItemAsync(itemId)).Version);
    }

    /// <summary>
    /// Creates a command that deletes a volume, alone or with its edition or series
    /// </summary>
    /// <param name="type">Type of the command</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The command</returns>
    private async Task<SyncCommand> CreateDeleteCommandAsync(string type, Guid volumeId)
    {
        var changes = await GetChangesAsync();
        var volume = changes.Volumes.Single(entity => entity.Id == volumeId);
        var edition = changes.Editions.Single(entity => entity.Id == volume.EditionId);

        return type switch
               {
                   nameof(DeleteSeriesCommand) => SyncCommandFactory.DeleteSeries(edition.SeriesId),
                   nameof(DeleteEditionCommand) => SyncCommandFactory.DeleteEdition(edition.Id),
                   _ => SyncCommandFactory.DeleteVolume(volumeId, volume.Version)
               };
    }

    /// <summary>
    /// Receives a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="isStatusCommand">Whether the volume is received by changing its status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ReceiveAsync(Guid volumeId, bool isStatusCommand)
    {
        await ApplyAsync(await CreateReceiveCommandAsync(volumeId, isStatusCommand));
    }

    /// <summary>
    /// Changes the status of a volume by hand
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="status">New status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SetStatusAsync(Guid volumeId, VolumeStatus status)
    {
        await ApplyAsync(SyncCommandFactory.SetStatus(volumeId, (await GetVolumeAsync(volumeId)).Version, status));
    }

    /// <summary>
    /// Cancels an item
    /// </summary>
    /// <param name="itemId">Identifier of the item</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task CancelAsync(Guid itemId)
    {
        await ApplyAsync(await CreateCancelCommandAsync(itemId));
    }

    /// <summary>
    /// Gets a volume from the change feed
    /// </summary>
    /// <param name="id">Identifier of the volume</param>
    /// <returns>The volume</returns>
    private async Task<VolumeDto> GetVolumeAsync(Guid id)
    {
        return (await GetChangesAsync()).Volumes.Single(volume => volume.Id == id);
    }

    /// <summary>
    /// Gets the version and the status of a volume from the change feed
    /// </summary>
    /// <param name="id">Identifier of the volume</param>
    /// <returns>The version and the status</returns>
    private async Task<(long Version, VolumeStatus Status)> GetVersionAndStatusAsync(Guid id)
    {
        var volume = await GetVolumeAsync(id);

        return (volume.Version, volume.Status);
    }

    /// <summary>
    /// Gets an order item from the change feed
    /// </summary>
    /// <param name="id">Identifier of the item</param>
    /// <returns>The item</returns>
    private async Task<OrderItemDto> GetItemAsync(Guid id)
    {
        return (await GetChangesAsync()).OrderItems.Single(item => item.Id == id);
    }

    /// <summary>
    /// Gets the status of volumes from the change feed
    /// </summary>
    /// <param name="ids">Identifiers of the volumes</param>
    /// <returns>The status in the order of the identifiers</returns>
    private async Task<IReadOnlyList<VolumeStatus>> GetStatusesAsync(IReadOnlyList<Guid> ids)
    {
        var volumes = (await GetChangesAsync()).Volumes.ToDictionary(volume => volume.Id);

        return ids.Select(id => volumes[id].Status)
                  .ToList();
    }

    /// <summary>
    /// Asserts that a command is rejected and changes no order, item or volume
    /// </summary>
    /// <param name="error">Expected reason</param>
    /// <param name="command">Command</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertNoEffectAsync(SyncCommandError error, SyncCommand command)
    {
        await AssertUnchangedAsync(command, SyncCommandStatus.Rejected, error);
    }

    /// <summary>
    /// Asserts that a command changes no order, item or volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="status">Expected outcome</param>
    /// <param name="error">Expected reason of a rejection</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertUnchangedAsync(SyncCommand command, SyncCommandStatus status = SyncCommandStatus.Applied, SyncCommandError? error = null)
    {
        var before = await GetChangesAsync();
        var result = Assert.Single(await SendAsync(command));
        var after = await GetChangesAsync();

        Assert.Equal((status, error), (result.Status, result.Error));
        Assert.Equal(before.Volumes, after.Volumes);
        Assert.Equal(before.Orders, after.Orders);
        Assert.Equal(before.OrderItems, after.OrderItems);
        Assert.Equal(before.Cursor, after.Cursor);
    }

    #endregion // Methods
}