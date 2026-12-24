using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Orders;

namespace Tsundoku.Server.Features.Orders;

/// <summary>
/// Adapts order items to changes of their volumes
/// </summary>
/// <remarks>
/// Only the tracked entities are changed. The <see cref="SyncCommandExecutor"/> saves them together with the change of the volume.
/// </remarks>
public sealed class OrderItemUpdater
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderItemUpdater"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    public OrderItemUpdater(TsundokuDbContext context)
    {
        _context = context;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Delivers the open item of a volume that was added first; without an open item, nothing changes
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="deliveredAt">Point in time of the delivery, which has to be the one stored as receipt of the volume</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task DeliverOpenItemAsync(Guid volumeId, DateTimeOffset deliveredAt, CancellationToken cancellationToken)
    {
        var items = await GetItemsAsync(volumeId, cancellationToken);
        var openItem = items.Find(item => OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt));

        openItem?.DeliveredAt = deliveredAt;
    }

    /// <summary>
    /// Reopens the item of a volume that was completed by a receipt; without such an item, nothing changes
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="receivedAt">Point in time of the receipt that is undone</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The receipt and the delivery were stored with the same point in time, which identifies the item.
    /// </remarks>
    public async Task ReopenItemAsync(Guid volumeId, DateTimeOffset receivedAt, CancellationToken cancellationToken)
    {
        var items = await GetItemsAsync(volumeId, cancellationToken);
        var deliveredItem = items.Find(item => item.DeliveredAt == receivedAt);

        deliveredItem?.DeliveredAt = null;
    }

    /// <summary>
    /// Deletes the items of deleted volumes, whatever their state; the orders stay
    /// </summary>
    /// <param name="volumeIds">Identifiers of the volumes</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RemoveItemsAsync(IReadOnlyCollection<Guid> volumeIds, CancellationToken cancellationToken)
    {
        var items = await _context.OrderItems
                                  .Where(item => volumeIds.Contains(item.VolumeId))
                                  .ToListAsync(cancellationToken);

        _context.OrderItems.RemoveRange(items);
    }

    /// <summary>
    /// Gets the items of a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The items ordered by their creation</returns>
    private Task<List<OrderItem>> GetItemsAsync(Guid volumeId, CancellationToken cancellationToken)
    {
        return _context.OrderItems
                       .Where(item => item.VolumeId == volumeId)
                       .OrderBy(item => item.Id)
                       .ToListAsync(cancellationToken);
    }

    #endregion // Methods
}