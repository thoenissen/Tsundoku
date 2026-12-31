using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Features.Orders;

/// <summary>
/// Applies the commands of orders and order items to the tracked entities
/// </summary>
/// <remarks>
/// The <see cref="SyncCommandExecutor"/> validates the commands, serializes them with every other writer and saves the changes.
/// </remarks>
public sealed class OrderCommandHandler
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderCommandHandler"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    public OrderCommandHandler(TsundokuDbContext context)
    {
        _context = context;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates an order with its items and sets the volumes to ordered. If one of the volumes cannot be ordered, nothing is created
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> CreateAsync(CreateOrderCommand command, CancellationToken cancellationToken)
    {
        var itemIds = command.Items
                             .Select(item => item.Id)
                             .ToList();

        if (await _context.Orders.FindIncludingDeletedAsync(command.EntityId, cancellationToken) != null
            || await _context.OrderItems.IncludingDeleted().AnyAsync(item => itemIds.Contains(item.Id), cancellationToken))
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        var volumeIds = command.Items
                               .Select(item => item.VolumeId)
                               .Distinct()
                               .ToList();

        var volumes = await _context.Volumes
                                    .IncludingDeleted()
                                    .Where(volume => volumeIds.Contains(volume.Id))
                                    .ToDictionaryAsync(volume => volume.Id, cancellationToken);

        foreach (var volumeId in volumeIds)
        {
            if (CheckVolume(volumes.GetValueOrDefault(volumeId)) is { } rejection)
            {
                return rejection;
            }
        }

        _context.Orders.Add(new Order
                            {
                                Id = command.EntityId,
                                Shop = command.Shop,
                                OrderDate = command.OrderDate,
                                Url = command.Url,
                                OrderNumber = command.OrderNumber
                            });

        _context.OrderItems.AddRange(command.Items.Select(item => new OrderItem
                                                                  {
                                                                      Id = item.Id,
                                                                      OrderId = command.EntityId,
                                                                      VolumeId = item.VolumeId,
                                                                      Price = item.Price,
                                                                      ExpectedDeliveryDate = item.ExpectedDeliveryDate
                                                                  }));

        foreach (var volume in volumes.Values)
        {
            volume.Status = VolumeStatus.Ordered;
        }

        return SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Replaces the editable values of an order
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> UpdateAsync(UpdateOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await _context.Orders.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (order == null || order.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(order);
        }

        order.Shop = command.Shop;
        order.OrderDate = command.OrderDate;
        order.Url = command.Url;
        order.OrderNumber = command.OrderNumber;

        return SyncCommandOutcome.Changed(command, order);
    }

    /// <summary>
    /// Deletes an order with its items in every state. The volumes of its open items go back on the wishlist, unless they are not ordered or
    /// open in another order
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> DeleteAsync(DeleteOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await _context.Orders.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (order == null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        if (order.IsDeleted)
        {
            return SyncCommandOutcome.Applied();
        }

        var items = await _context.OrderItems
                                  .Where(item => item.OrderId == order.Id)
                                  .ToListAsync(cancellationToken);

        var volumeIds = items.Where(IsOpen)
                             .Select(item => item.VolumeId)
                             .Distinct()
                             .ToList();

        var volumes = await _context.Volumes
                                    .Where(volume => volumeIds.Contains(volume.Id))
                                    .ToListAsync(cancellationToken);

        var otherItems = await _context.OrderItems
                                       .Where(item => item.OrderId != order.Id && volumeIds.Contains(item.VolumeId))
                                       .ToListAsync(cancellationToken);

        foreach (var volume in volumes)
        {
            volume.Status = OrderItemRules.GetStatusAfterCancellation(volume.Status, otherItems.Exists(item => item.VolumeId == volume.Id && IsOpen(item)));
        }

        _context.OrderItems.RemoveRange(items);
        _context.Orders.Remove(order);

        return SyncCommandOutcome.Changed(command, order);
    }

    /// <summary>
    /// Adds a volume to an order and sets it to ordered
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> AddItemAsync(AddOrderItemCommand command, CancellationToken cancellationToken)
    {
        if (await _context.OrderItems.FindIncludingDeletedAsync(command.EntityId, cancellationToken) != null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        var order = await _context.Orders.FindIncludingDeletedAsync(command.OrderId, cancellationToken);

        if (order == null || order.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(order);
        }

        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.VolumeId, cancellationToken);

        if (CheckVolume(volume) is { } rejection)
        {
            return rejection;
        }

        _context.OrderItems.Add(new OrderItem
                                {
                                    Id = command.EntityId,
                                    OrderId = command.OrderId,
                                    VolumeId = command.VolumeId,
                                    Price = command.Price,
                                    ExpectedDeliveryDate = command.ExpectedDeliveryDate
                                });

        volume?.Status = VolumeStatus.Ordered;

        return SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Replaces the editable values of an order item, which can also be cancelled or delivered
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> UpdateItemAsync(UpdateOrderItemCommand command, CancellationToken cancellationToken)
    {
        var item = await _context.OrderItems.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (item == null || item.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(item);
        }

        item.Price = command.Price;
        item.ExpectedDeliveryDate = command.ExpectedDeliveryDate;

        return SyncCommandOutcome.Changed(command, item);
    }

    /// <summary>
    /// Cancels an order item and puts its volume back on the wishlist, unless the volume is not ordered or another item is open
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> CancelItemAsync(CancelOrderItemCommand command, CancellationToken cancellationToken)
    {
        var item = await _context.OrderItems.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (item == null || item.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(item);
        }

        if (item.IsCancelled)
        {
            // The status of the volume may have been changed since the cancellation, so it must not be reset again.
            return SyncCommandOutcome.Applied();
        }

        if (item.DeliveredAt != null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.OrderItemDelivered);
        }

        // An item is deleted together with its volume, so the volume of this item exists.
        var volume = await _context.Volumes.SingleAsync(entity => entity.Id == item.VolumeId, cancellationToken);

        var otherItems = await _context.OrderItems
                                       .Where(entity => entity.VolumeId == item.VolumeId && entity.Id != item.Id)
                                       .ToListAsync(cancellationToken);

        item.IsCancelled = true;
        volume.Status = OrderItemRules.GetStatusAfterCancellation(volume.Status, otherItems.Exists(IsOpen));

        return SyncCommandOutcome.Changed(command, item);
    }

    /// <summary>
    /// Checks whether the delivery of an order item is outstanding
    /// </summary>
    /// <param name="item">Item</param>
    /// <returns><see langword="true"/> if the item is open</returns>
    private static bool IsOpen(OrderItem item)
    {
        return OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt);
    }

    /// <summary>
    /// Checks whether a volume can be ordered
    /// </summary>
    /// <param name="volume">Volume, or <see langword="null"/> if it does not exist</param>
    /// <returns>The rejection, or <see langword="null"/> if the volume can be ordered</returns>
    private static SyncCommandOutcome? CheckVolume(Volume? volume)
    {
        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        return OrderItemRules.CanBeOrdered(volume.Status)
                   ? null
                   : SyncCommandOutcome.Rejected(SyncCommandError.VolumeReceived);
    }

    #endregion // Methods
}