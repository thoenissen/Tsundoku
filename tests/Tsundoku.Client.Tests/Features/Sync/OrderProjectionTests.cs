using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests how commands couple the orders with the status of the volumes on the client
/// </summary>
public sealed class OrderProjectionTests
{
    #region Fields

    /// <summary>
    /// Point in time of the first receipt
    /// </summary>
    private static readonly DateTimeOffset _receivedAt = new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Entities changed by the commands
    /// </summary>
    private readonly CollectionState _state = new();

    /// <summary>
    /// Existing volumes, each of another series
    /// </summary>
    private readonly List<VolumeDto> _volumes = [];

    /// <summary>
    /// Identifiers of the items; an item with a smaller index was added earlier
    /// </summary>
    private readonly List<Guid> _itemIds = Enumerable.Range(0, 5)
                                                     .Select(day => Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(day)))
                                                     .ToList();

    /// <summary>
    /// Point in time of the next receipt, which moves on, so that every receipt can be told apart
    /// </summary>
    private DateTimeOffset _now = _receivedAt;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderProjectionTests"/> class
    /// </summary>
    public OrderProjectionTests()
    {
        for (var index = 1; index <= 4; index++)
        {
            var series = SyncTestData.CreateSeries(index);
            var edition = SyncTestData.CreateEdition(series);
            var volume = SyncTestData.CreateVolume(edition);

            _state.Series.Add(series.Id, series);
            _state.Editions.Add(edition.Id, edition);
            _state.Volumes.Add(volume.Id, volume);
            _volumes.Add(volume);
        }
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creating an order with volumes of several series and adding an item set every volume to ordered
    /// </summary>
    [Fact]
    public void OrderingSetsVolumesToOrdered()
    {
        var create = SyncTestData.CreateOrderCommand(_volumes.Take(3).Select(volume => SyncTestData.CreateNewItem(volume.Id)).ToArray());
        var add = SyncTestData.CreateAddItemCommand(create.EntityId, _volumes[3].Id);

        Apply(create);

        Assert.All(_volumes.Take(3), AssertOrdered);
        Assert.Equal(_volumes[3], _state.Volumes[_volumes[3].Id]);

        Apply(add);

        Assert.All(_volumes, AssertOrdered);
        Assert.Equal([create.EntityId], _state.Orders.Keys);
        Assert.Equal(create.Items
                           .Select(item => SyncTestData.CreateOrderItem(create.EntityId, item.VolumeId, item.Id))
                           .Append(SyncTestData.CreateOrderItem(create.EntityId, add.VolumeId, add.EntityId))
                           .OrderBy(item => item.Id),
                     _state.OrderItems.Values.OrderBy(item => item.Id));
    }

    /// <summary>
    /// If one volume of a new order is unknown, deleted or already received, the command has no effect at all
    /// </summary>
    [Fact]
    public void OrderWithUnavailableVolumeHasNoEffect()
    {
        var valid = SyncTestData.CreateNewItem(_volumes[0].Id);

        MakeUnavailable();

        foreach (var volumeId in new[] { Guid.CreateVersion7(), _volumes[1].Id, _volumes[2].Id })
        {
            AssertNoEffect(SyncTestData.CreateOrderCommand(valid, SyncTestData.CreateNewItem(volumeId)));
        }
    }

    /// <summary>
    /// An unknown, deleted or already received volume cannot be added to an order
    /// </summary>
    [Fact]
    public void AddingUnavailableVolumeHasNoEffect()
    {
        var orderId = Order(_volumes[0].Id, GetItemId(1));

        MakeUnavailable();

        foreach (var volumeId in new[] { Guid.CreateVersion7(), _volumes[1].Id, _volumes[2].Id })
        {
            AssertNoEffect(SyncTestData.CreateAddItemCommand(orderId, volumeId));
        }

        Assert.Equal((VolumeStatus.Received, _receivedAt), (_state.Volumes[_volumes[2].Id].Status, _state.Volumes[_volumes[2].Id].ReceivedAt));
    }

    /// <summary>
    /// A volume cannot be added to an unknown order
    /// </summary>
    [Fact]
    public void AddingToUnknownOrderHasNoEffect()
    {
        AssertNoEffect(SyncTestData.CreateAddItemCommand(Guid.CreateVersion7(), _volumes[0].Id));
    }

    /// <summary>
    /// An order or item with the identifier of an existing one, possibly a deleted one, is not created and does not change the volume
    /// </summary>
    [Fact]
    public void ExistingIdHasNoEffect()
    {
        var existingId = GetItemId(1);
        var deletedId = GetItemId(2);
        var orderId = Order(_volumes[0].Id, existingId);

        Order(_volumes[1].Id, deletedId);
        Apply(CreateDeleteVolumeCommand(_volumes[1].Id));

        AssertNoEffect(SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(_volumes[2].Id)) with
                                                                                                   {
                                                                                                       EntityId = orderId
                                                                                                   });

        foreach (var itemId in new[] { existingId, deletedId })
        {
            AssertNoEffect(SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(_volumes[3].Id), SyncTestData.CreateNewItem(_volumes[2].Id, itemId)));
            AssertNoEffect(SyncTestData.CreateAddItemCommand(orderId, _volumes[2].Id, itemId));
        }
    }

    /// <summary>
    /// Receiving a volume delivers its open item at the same point in time and leaves a cancelled one untouched
    /// </summary>
    /// <param name="isStatusCommand">Whether the volume is received by changing its status</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReceivingDeliversOpenItem(bool isStatusCommand)
    {
        var cancelledId = GetItemId(1);
        var openId = GetItemId(2);

        Order(_volumes[0].Id, cancelledId);
        Cancel(cancelledId);
        Order(_volumes[0].Id, openId);

        var cancelled = GetItem(cancelledId);
        var open = GetItem(openId);
        var ordered = GetVolume(_volumes[0].Id);

        Receive(_volumes[0].Id, isStatusCommand);

        var received = GetVolume(_volumes[0].Id);

        Assert.Equal(_receivedAt, received.ReceivedAt);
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
                     GetItem(openId));
        Assert.Equal(cancelled, GetItem(cancelledId));
    }

    /// <summary>
    /// A volume can be received without an order
    /// </summary>
    [Fact]
    public void VolumeIsReceivedWithoutOrder()
    {
        Receive(_volumes[0].Id, false);

        var received = GetVolume(_volumes[0].Id);

        Assert.Equal(_receivedAt, received.ReceivedAt);
        Assert.Equal((2, VolumeStatus.Received), (received.Version, received.Status));
    }

    /// <summary>
    /// Of several open items, receiving the volume delivers the one that was added first
    /// </summary>
    /// <param name="isStatusCommand">Whether the volume is received by changing its status</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReceivingDeliversOnlyFirstOpenItem(bool isStatusCommand)
    {
        var firstId = GetItemId(1);
        var secondId = GetItemId(2);

        Order(_volumes[0].Id, secondId);
        Order(_volumes[0].Id, firstId);

        var second = GetItem(secondId);

        Receive(_volumes[0].Id, isStatusCommand);

        var received = GetVolume(_volumes[0].Id);

        Assert.Equal(_receivedAt, received.ReceivedAt);
        Assert.Equal(received.ReceivedAt, GetItem(firstId).DeliveredAt);
        Assert.Equal(second, GetItem(secondId));
    }

    /// <summary>
    /// Receiving a received volume again neither delivers a further item nor changes the point in time
    /// </summary>
    [Fact]
    public void ReceivingAgainChangesNothing()
    {
        Order(_volumes[0].Id, GetItemId(2));
        Order(_volumes[0].Id, GetItemId(1));
        Receive(_volumes[0].Id, false);

        AssertNoEffect(CreateReceiveCommand(_volumes[0].Id, false));
        AssertNoEffect(CreateReceiveCommand(_volumes[0].Id, true));
    }

    /// <summary>
    /// Changing a received volume back to ordered reopens the item completed by this receipt only, which the next receipt delivers again
    /// </summary>
    /// <param name="earlierDay">Day that determines the identifier of the item delivered first</param>
    /// <param name="laterDay">Day that determines the identifier of the item delivered later</param>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void UndoingReceiptReopensItem(int earlierDay, int laterDay)
    {
        var earlierId = GetItemId(earlierDay);
        var laterId = GetItemId(laterDay);

        Order(_volumes[0].Id, earlierId);
        Receive(_volumes[0].Id, false);
        SetStatus(_volumes[0].Id, VolumeStatus.Wishlist);
        Order(_volumes[0].Id, laterId);

        var earlier = GetItem(earlierId);

        Receive(_volumes[0].Id, false);

        var firstReceipt = GetVolume(_volumes[0].Id).ReceivedAt;

        Assert.NotNull(earlier.DeliveredAt);
        Assert.NotEqual(earlier.DeliveredAt, firstReceipt);
        Assert.Equal(firstReceipt, GetItem(laterId).DeliveredAt);

        SetStatus(_volumes[0].Id, VolumeStatus.Ordered);

        Assert.Null(GetVolume(_volumes[0].Id).ReceivedAt);
        Assert.Null(GetItem(laterId).DeliveredAt);
        Assert.Equal(earlier, GetItem(earlierId));

        Receive(_volumes[0].Id, false);

        var secondReceipt = GetVolume(_volumes[0].Id).ReceivedAt;

        Assert.NotNull(secondReceipt);
        Assert.NotEqual(firstReceipt, secondReceipt);
        Assert.Equal(secondReceipt, GetItem(laterId).DeliveredAt);
        Assert.Equal(earlier, GetItem(earlierId));
    }

    /// <summary>
    /// A volume that was on the wishlist despite its open item gets this status back after the status ordered has reopened the item
    /// </summary>
    [Fact]
    public void UndoingReceiptOfWishlistVolumeReopensItem()
    {
        var itemId = GetItemId(1);

        Order(_volumes[0].Id, itemId);
        SetStatus(_volumes[0].Id, VolumeStatus.Wishlist);
        Receive(_volumes[0].Id, false);

        var version = GetVolume(_volumes[0].Id).Version;

        Assert.NotNull(GetItem(itemId).DeliveredAt);

        SetStatus(_volumes[0].Id, VolumeStatus.Ordered);

        Assert.Equal(version + 1, GetVolume(_volumes[0].Id).Version);

        SetStatus(_volumes[0].Id, VolumeStatus.Wishlist);

        var volume = GetVolume(_volumes[0].Id);

        Assert.Equal((version + 2, VolumeStatus.Wishlist, null), (volume.Version, volume.Status, volume.ReceivedAt));
        Assert.Null(GetItem(itemId).DeliveredAt);
    }

    /// <summary>
    /// No other manual status change opens, delivers or cancels an item
    /// </summary>
    /// <param name="status">Status set by hand</param>
    [Theory]
    [InlineData(VolumeStatus.NotOwned)]
    [InlineData(VolumeStatus.Wishlist)]
    public void OtherStatusChangesKeepItems(VolumeStatus status)
    {
        var itemId = GetItemId(1);

        Order(_volumes[0].Id, itemId);

        var open = GetItem(itemId);

        SetStatus(_volumes[0].Id, status);

        Assert.Equal(open, GetItem(itemId));

        Receive(_volumes[0].Id, true);

        var delivered = GetItem(itemId);

        Assert.NotNull(delivered.DeliveredAt);

        SetStatus(_volumes[0].Id, status);

        Assert.Equal(delivered, GetItem(itemId));

        SetStatus(_volumes[0].Id, VolumeStatus.Ordered);

        Assert.Equal(delivered, GetItem(itemId));
    }

    /// <summary>
    /// Cancelling the only open item puts the volume back on the wishlist
    /// </summary>
    [Fact]
    public void CancellingResetsVolumeToWishlist()
    {
        var itemId = GetItemId(1);

        Order(_volumes[0].Id, itemId);

        var item = GetItem(itemId);
        var ordered = GetVolume(_volumes[0].Id);

        Cancel(itemId);

        Assert.Equal(item with
                          {
                              Version = 2,
                              IsCancelled = true
                          },
                     GetItem(itemId));
        Assert.Equal(ordered with
                             {
                                 Version = 3,
                                 Status = VolumeStatus.Wishlist
                             },
                     GetVolume(_volumes[0].Id));
    }

    /// <summary>
    /// The volume stays ordered while another item is open
    /// </summary>
    [Fact]
    public void CancellingKeepsVolumeWithOtherOpenItem()
    {
        var itemId = GetItemId(1);

        Order(_volumes[0].Id, itemId);
        Order(_volumes[0].Id, GetItemId(2));

        var ordered = GetVolume(_volumes[0].Id);

        Cancel(itemId);

        Assert.Equal(VolumeStatus.Ordered, ordered.Status);
        Assert.Equal(ordered, GetVolume(_volumes[0].Id));
        Assert.True(GetItem(itemId).IsCancelled);

        Cancel(GetItemId(2));

        Assert.Equal(VolumeStatus.Wishlist, GetVolume(_volumes[0].Id).Status);
    }

    /// <summary>
    /// Cancelling the item left open by a receipt keeps the volume received
    /// </summary>
    [Fact]
    public void CancellingKeepsReceivedVolume()
    {
        Order(_volumes[0].Id, GetItemId(2));
        Order(_volumes[0].Id, GetItemId(1));
        Receive(_volumes[0].Id, false);

        var received = GetVolume(_volumes[0].Id);

        Cancel(GetItemId(2));

        Assert.Equal(VolumeStatus.Received, received.Status);
        Assert.NotNull(received.ReceivedAt);
        Assert.Equal(received, GetVolume(_volumes[0].Id));
        Assert.True(GetItem(GetItemId(2)).IsCancelled);
    }

    /// <summary>
    /// Cancelling an item keeps a status other than ordered that was set by hand
    /// </summary>
    [Fact]
    public void CancellingKeepsManualStatus()
    {
        var itemId = GetItemId(1);

        Order(_volumes[0].Id, itemId);
        SetStatus(_volumes[0].Id, VolumeStatus.NotOwned);

        var volume = GetVolume(_volumes[0].Id);

        Cancel(itemId);

        Assert.Equal(VolumeStatus.NotOwned, volume.Status);
        Assert.Equal(volume, GetVolume(_volumes[0].Id));
        Assert.True(GetItem(itemId).IsCancelled);
    }

    /// <summary>
    /// Cancelling a cancelled item does not touch a volume whose status was changed since
    /// </summary>
    [Fact]
    public void CancellingAgainKeepsNewStatus()
    {
        var itemId = GetItemId(1);

        Order(_volumes[0].Id, itemId);
        Cancel(itemId);
        SetStatus(_volumes[0].Id, VolumeStatus.Ordered);

        AssertNoEffect(CreateCancelCommand(itemId));
    }

    /// <summary>
    /// A delivered item cannot be cancelled until the receipt is undone
    /// </summary>
    [Fact]
    public void DeliveredItemCannotBeCancelled()
    {
        var itemId = GetItemId(1);

        Order(_volumes[0].Id, itemId);
        Receive(_volumes[0].Id, false);

        AssertNoEffect(CreateCancelCommand(itemId));

        SetStatus(_volumes[0].Id, VolumeStatus.Ordered);
        Cancel(itemId);

        var volume = GetVolume(_volumes[0].Id);

        Assert.True(GetItem(itemId).IsCancelled);
        Assert.Equal((VolumeStatus.Wishlist, null), (volume.Status, volume.ReceivedAt));
    }

    /// <summary>
    /// Deleting a volume, alone or with its edition or series, deletes its items in every state, but neither the order nor other items
    /// </summary>
    /// <param name="type">Type of the deleting command</param>
    [Theory]
    [InlineData(nameof(DeleteVolumeCommand))]
    [InlineData(nameof(DeleteEditionCommand))]
    [InlineData(nameof(DeleteSeriesCommand))]
    public void DeletingVolumeDeletesOrderItems(string type)
    {
        var deliveredId = GetItemId(1);
        var cancelledId = GetItemId(2);
        var openId = GetItemId(3);
        var otherId = GetItemId(4);

        Order(_volumes[0].Id, deliveredId);
        Receive(_volumes[0].Id, false);
        SetStatus(_volumes[0].Id, VolumeStatus.Wishlist);
        Order(_volumes[0].Id, cancelledId);
        Cancel(cancelledId);
        Order(_volumes[0].Id, openId);
        Order(_volumes[1].Id, otherId);

        var before = new CollectionState(_state);

        Apply(CreateDeleteCommand(type, _volumes[0].Id));

        foreach (var item in before.OrderItems.Values.Where(item => item.Id != otherId))
        {
            Assert.Equal(item with
                              {
                                  Version = item.Version + 1,
                                  IsDeleted = true
                              },
                         GetItem(item.Id));
        }

        Assert.Equal(before.OrderItems.Values.Single(item => item.Id == otherId), GetItem(otherId));
        Assert.Equal(before.Orders, _state.Orders);

        AssertNoEffect(CreateUpdateItemCommand(openId, 9.99m, null));
        AssertNoEffect(CreateCancelCommand(openId));
    }

    /// <summary>
    /// Deleting an order deletes its items in every state, but neither another order nor the items of it
    /// </summary>
    [Fact]
    public void DeletingOrderDeletesItems()
    {
        var create = SyncTestData.CreateOrderCommand(_volumes.Take(3)
                                                             .Select((volume, index) => SyncTestData.CreateNewItem(volume.Id, GetItemId(index)))
                                                             .ToArray());

        Apply(create);
        Receive(_volumes[1].Id, false);
        Cancel(GetItemId(2));

        var otherId = Order(_volumes[3].Id, GetItemId(3));
        var before = new CollectionState(_state);

        Apply(CreateDeleteOrderCommand(create.EntityId));

        Assert.Equal(before.Orders[create.EntityId] with
                                                    {
                                                        Version = 2,
                                                        IsDeleted = true
                                                    },
                     _state.Orders[create.EntityId]);

        foreach (var itemId in _itemIds.Take(3))
        {
            var item = before.OrderItems[itemId];

            Assert.Equal(item with
                              {
                                  Version = item.Version + 1,
                                  IsDeleted = true
                              },
                         GetItem(itemId));
        }

        Assert.Equal(before.Orders[otherId], _state.Orders[otherId]);
        Assert.Equal(before.OrderItems[GetItemId(3)], GetItem(GetItemId(3)));
        Assert.Equal(before.Volumes[_volumes[3].Id], GetVolume(_volumes[3].Id));

        AssertNoEffect(CreateDeleteOrderCommand(create.EntityId));
    }

    /// <summary>
    /// Deleting an order puts the volume of an open item back on the wishlist, which changes the volume once, however many of the items are open
    /// </summary>
    [Fact]
    public void DeletingOrderResetsVolumesToWishlist()
    {
        var create = SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(_volumes[0].Id),
                                                     SyncTestData.CreateNewItem(_volumes[1].Id),
                                                     SyncTestData.CreateNewItem(_volumes[1].Id));

        Apply(create);

        var ordered = _volumes.Take(2).Select(volume => GetVolume(volume.Id)).ToList();

        Apply(CreateDeleteOrderCommand(create.EntityId));

        Assert.All(ordered,
                   volume =>
                   {
                       Assert.Equal(VolumeStatus.Ordered, volume.Status);
                       Assert.Equal(volume with
                                           {
                                               Version = volume.Version + 1,
                                               Status = VolumeStatus.Wishlist
                                           },
                                    GetVolume(volume.Id));
                   });
    }

    /// <summary>
    /// A volume with an open item in another order stays ordered until that order is deleted as well
    /// </summary>
    [Fact]
    public void DeletingOrderKeepsVolumeWithOpenItemInOtherOrder()
    {
        var orderId = Order(_volumes[0].Id, GetItemId(1));
        var otherId = Order(_volumes[0].Id, GetItemId(2));
        var ordered = GetVolume(_volumes[0].Id);

        Apply(CreateDeleteOrderCommand(orderId));

        Assert.Equal(VolumeStatus.Ordered, ordered.Status);
        Assert.Equal(ordered, GetVolume(_volumes[0].Id));

        Apply(CreateDeleteOrderCommand(otherId));

        Assert.Equal(VolumeStatus.Wishlist, GetVolume(_volumes[0].Id).Status);
    }

    /// <summary>
    /// A received volume stays received with its date, even if a further item of it is still open
    /// </summary>
    [Fact]
    public void DeletingOrderKeepsReceivedVolume()
    {
        var create = SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(_volumes[0].Id), SyncTestData.CreateNewItem(_volumes[0].Id));

        Apply(create);
        Receive(_volumes[0].Id, false);

        var received = GetVolume(_volumes[0].Id);

        Apply(CreateDeleteOrderCommand(create.EntityId));

        Assert.Equal((VolumeStatus.Received, _receivedAt), (received.Status, received.ReceivedAt));
        Assert.Equal(received, GetVolume(_volumes[0].Id));
    }

    /// <summary>
    /// Deleting an order keeps a status that was set by hand: one other than ordered for an open item, and any for a cancelled item
    /// </summary>
    [Fact]
    public void DeletingOrderKeepsManualStatus()
    {
        var create = SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(_volumes[0].Id, GetItemId(1)),
                                                     SyncTestData.CreateNewItem(_volumes[1].Id, GetItemId(2)));

        Apply(create);
        SetStatus(_volumes[0].Id, VolumeStatus.NotOwned);
        Cancel(GetItemId(2));
        SetStatus(_volumes[1].Id, VolumeStatus.Ordered);

        var before = new CollectionState(_state);

        Apply(CreateDeleteOrderCommand(create.EntityId));

        Assert.Equal((VolumeStatus.NotOwned, VolumeStatus.Ordered), (GetVolume(_volumes[0].Id).Status, GetVolume(_volumes[1].Id).Status));
        Assert.Equal(before.Volumes, _state.Volumes);
    }

    /// <summary>
    /// A volume cannot be added to a deleted order
    /// </summary>
    [Fact]
    public void AddingToDeletedOrderHasNoEffect()
    {
        var orderId = Order(_volumes[0].Id, GetItemId(1));

        Apply(CreateDeleteOrderCommand(orderId));

        AssertNoEffect(SyncTestData.CreateAddItemCommand(orderId, _volumes[1].Id));
    }

    /// <summary>
    /// Updates replace every editable value, also of a delivered item, and can remove optional ones
    /// </summary>
    [Fact]
    public void UpdatingReplacesEveryValue()
    {
        var itemId = GetItemId(1);
        var create = SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(_volumes[0].Id, itemId) with
                                                                                                        {
                                                                                                            Price = 12.99m,
                                                                                                            ExpectedDeliveryDate = new DateOnly(2026, 12, 15)
                                                                                                        }) with
                                                                                                           {
                                                                                                               Url = "https://example.com/orders/1",
                                                                                                               OrderNumber = "A-1"
                                                                                                           };

        Apply(create);

        var order = new OrderDto
                    {
                        Id = create.EntityId,
                        Version = 1,
                        Shop = "Shop",
                        OrderDate = new DateOnly(2026, 12, 1),
                        Url = "https://example.com/orders/1",
                        OrderNumber = "A-1"
                    };

        Assert.Equal(order, _state.Orders[create.EntityId]);

        Receive(_volumes[0].Id, false);

        var item = GetItem(itemId);

        Assert.Equal((create.EntityId, _volumes[0].Id), (item.OrderId, item.VolumeId));
        Assert.Equal((12.99m, new DateOnly(2026, 12, 15)), (item.Price, item.ExpectedDeliveryDate));
        Assert.NotNull(item.DeliveredAt);

        Apply(CreateUpdateOrderCommand(order.Id, "https://example.com/orders/2", "A-2"));
        Apply(CreateUpdateItemCommand(itemId, 9.99m, new DateOnly(2026, 12, 20)));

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

        Assert.Equal(order, _state.Orders[create.EntityId]);
        Assert.Equal(item, GetItem(itemId));

        Apply(CreateUpdateOrderCommand(order.Id));
        Apply(CreateUpdateItemCommand(itemId));

        Assert.Equal(order with
                           {
                               Version = 3,
                               Url = null,
                               OrderNumber = null
                           },
                     _state.Orders[create.EntityId]);
        Assert.Equal(item with
                          {
                              Version = 4,
                              Price = null,
                              ExpectedDeliveryDate = null
                          },
                     GetItem(itemId));
    }

    /// <summary>
    /// Creates a command that changes every value of an order
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <param name="url">New address</param>
    /// <param name="orderNumber">New order number</param>
    /// <returns>The command</returns>
    private static UpdateOrderCommand CreateUpdateOrderCommand(Guid orderId, string? url = null, string? orderNumber = null)
    {
        return new UpdateOrderCommand
               {
                   EntityId = orderId,
                   BaseVersion = 1,
                   Shop = "Changed shop",
                   OrderDate = new DateOnly(2026, 12, 2),
                   Url = url,
                   OrderNumber = orderNumber
               };
    }

    /// <summary>
    /// Creates a command that changes every value of an item
    /// </summary>
    /// <param name="itemId">Identifier of the item</param>
    /// <param name="price">New price</param>
    /// <param name="expectedDeliveryDate">New expected delivery date</param>
    /// <returns>The command</returns>
    private static UpdateOrderItemCommand CreateUpdateItemCommand(Guid itemId, decimal? price = null, DateOnly? expectedDeliveryDate = null)
    {
        return new UpdateOrderItemCommand
               {
                   EntityId = itemId,
                   BaseVersion = 1,
                   Price = price,
                   ExpectedDeliveryDate = expectedDeliveryDate
               };
    }

    /// <summary>
    /// Creates a command that cancels an item
    /// </summary>
    /// <param name="itemId">Identifier of the item</param>
    /// <returns>The command</returns>
    private static CancelOrderItemCommand CreateCancelCommand(Guid itemId)
    {
        return new CancelOrderItemCommand
               {
                   EntityId = itemId,
                   BaseVersion = 1
               };
    }

    /// <summary>
    /// Creates a command that deletes an order
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    /// <returns>The command</returns>
    private static DeleteOrderCommand CreateDeleteOrderCommand(Guid orderId)
    {
        return new DeleteOrderCommand
               {
                   EntityId = orderId,
                   BaseVersion = 1
               };
    }

    /// <summary>
    /// Creates a command that deletes a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The command</returns>
    private static DeleteVolumeCommand CreateDeleteVolumeCommand(Guid volumeId)
    {
        return new DeleteVolumeCommand
               {
                   EntityId = volumeId,
                   BaseVersion = 1
               };
    }

    /// <summary>
    /// Creates a command that receives a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="isStatusCommand">Whether the command changes the status</param>
    /// <returns>The command</returns>
    private static SyncCommand CreateReceiveCommand(Guid volumeId, bool isStatusCommand)
    {
        return isStatusCommand
                   ? new SetVolumeStatusCommand
                     {
                         EntityId = volumeId,
                         BaseVersion = 1,
                         Status = VolumeStatus.Received
                     }
                   : new MarkVolumeReceivedCommand
                     {
                         EntityId = volumeId,
                         BaseVersion = 1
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
    /// Creates a command that deletes a volume, alone or with its edition or series
    /// </summary>
    /// <param name="type">Type of the command</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The command</returns>
    private SyncCommand CreateDeleteCommand(string type, Guid volumeId)
    {
        var edition = _state.Editions[_state.Volumes[volumeId].EditionId];

        return type switch
               {
                   nameof(DeleteSeriesCommand) => new DeleteSeriesCommand
                                                  {
                                                      EntityId = edition.SeriesId,
                                                      BaseVersion = 1
                                                  },
                   nameof(DeleteEditionCommand) => new DeleteEditionCommand
                                                   {
                                                       EntityId = edition.Id,
                                                       BaseVersion = 1
                                                   },
                   _ => CreateDeleteVolumeCommand(volumeId)
               };
    }

    /// <summary>
    /// Deletes the second volume and receives the third
    /// </summary>
    private void MakeUnavailable()
    {
        Apply(CreateDeleteVolumeCommand(_volumes[1].Id));
        Receive(_volumes[2].Id, false);
    }

    /// <summary>
    /// Creates an order with one item
    /// </summary>
    /// <param name="volumeId">Identifier of the ordered volume</param>
    /// <param name="itemId">Identifier of the item</param>
    /// <returns>The identifier of the order</returns>
    private Guid Order(Guid volumeId, Guid itemId)
    {
        var command = SyncTestData.CreateOrderCommand(SyncTestData.CreateNewItem(volumeId, itemId));

        Apply(command);

        return command.EntityId;
    }

    /// <summary>
    /// Receives a volume at a new point in time
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="isStatusCommand">Whether the volume is received by changing its status</param>
    private void Receive(Guid volumeId, bool isStatusCommand)
    {
        Apply(CreateReceiveCommand(volumeId, isStatusCommand));
    }

    /// <summary>
    /// Changes the status of a volume by hand
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="status">New status</param>
    private void SetStatus(Guid volumeId, VolumeStatus status)
    {
        Apply(SyncTestData.CreateStatusCommand(GetVolume(volumeId), status));
    }

    /// <summary>
    /// Cancels an item
    /// </summary>
    /// <param name="itemId">Identifier of the item</param>
    private void Cancel(Guid itemId)
    {
        Apply(CreateCancelCommand(itemId));
    }

    /// <summary>
    /// Gets a volume
    /// </summary>
    /// <param name="id">Identifier of the volume</param>
    /// <returns>The volume</returns>
    private VolumeDto GetVolume(Guid id)
    {
        return _state.Volumes[id];
    }

    /// <summary>
    /// Gets an order item
    /// </summary>
    /// <param name="id">Identifier of the item</param>
    /// <returns>The item</returns>
    private OrderItemDto GetItem(Guid id)
    {
        return _state.OrderItems[id];
    }

    /// <summary>
    /// Applies a command. A receipt moves the clock on, so the next one has another point in time
    /// </summary>
    /// <param name="command">Command</param>
    private void Apply(SyncCommand command)
    {
        CommandProjection.Apply(_state, command, _now);

        if (command is MarkVolumeReceivedCommand or SetVolumeStatusCommand { Status: VolumeStatus.Received })
        {
            _now = _now.AddHours(1);
        }
    }

    /// <summary>
    /// Asserts that a volume was only changed to ordered
    /// </summary>
    /// <param name="volume">Volume before the order</param>
    private void AssertOrdered(VolumeDto volume)
    {
        Assert.Equal(volume with
                            {
                                Version = 2,
                                Status = VolumeStatus.Ordered
                            },
                     GetVolume(volume.Id));
    }

    /// <summary>
    /// Asserts that a command changes no order, item or volume
    /// </summary>
    /// <param name="command">Command</param>
    private void AssertNoEffect(SyncCommand command)
    {
        var before = new CollectionState(_state);

        Apply(command);

        Assert.Equal(before.Volumes, _state.Volumes);
        Assert.Equal(before.Orders, _state.Orders);
        Assert.Equal(before.OrderItems, _state.OrderItems);
    }

    #endregion // Methods
}