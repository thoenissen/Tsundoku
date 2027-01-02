using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.Orders;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Features.Volumes;

/// <summary>
/// Applies the commands of volumes to the tracked entities
/// </summary>
/// <remarks>
/// The <see cref="SyncCommandExecutor"/> validates the commands, serializes them with every other writer and saves the changes.
/// </remarks>
public sealed class VolumeCommandHandler
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    /// <summary>
    /// Adapts the order items of the volumes
    /// </summary>
    private readonly OrderItemUpdater _orderItemUpdater;

    /// <summary>
    /// Adapts the manual read states of the volumes
    /// </summary>
    private readonly VolumeReadOverrideUpdater _readOverrideUpdater;

    /// <summary>
    /// Provides the current point in time, which limits the one of a receipt
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeCommandHandler"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="orderItemUpdater">Adapts the order items of the volumes</param>
    /// <param name="readOverrideUpdater">Adapts the manual read states of the volumes</param>
    /// <param name="timeProvider">Provides the current point in time, which limits the one of a receipt</param>
    public VolumeCommandHandler(TsundokuDbContext context, OrderItemUpdater orderItemUpdater, VolumeReadOverrideUpdater readOverrideUpdater, TimeProvider timeProvider)
    {
        _context = context;
        _orderItemUpdater = orderItemUpdater;
        _readOverrideUpdater = readOverrideUpdater;
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> CreateAsync(CreateVolumeCommand command, CancellationToken cancellationToken)
    {
        if (await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken) != null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        var edition = await _context.Editions.FindIncludingDeletedAsync(command.EditionId, cancellationToken);

        if (edition == null || edition.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(edition);
        }

        if (await IsIsbnUsedByOtherVolumeAsync(command, cancellationToken))
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.DuplicateIsbn);
        }

        _context.Volumes.Add(new Volume
                             {
                                 Id = command.EntityId,
                                 EditionId = command.EditionId,
                                 Number = command.Number,
                                 Label = command.Label,
                                 Isbn = command.Isbn,
                                 ReleaseDate = command.ReleaseDate,
                                 ListPrice = command.ListPrice,
                                 Status = VolumeStatus.NotOwned
                             });

        return SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Replaces the editable values of a volume except its status
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> UpdateAsync(UpdateVolumeCommand command, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        if (await IsIsbnUsedByOtherVolumeAsync(command, cancellationToken))
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.DuplicateIsbn);
        }

        volume.Number = command.Number;
        volume.Label = command.Label;
        volume.Isbn = command.Isbn;
        volume.ReleaseDate = command.ReleaseDate;
        volume.ListPrice = command.ListPrice;

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Deletes a volume with its order items and its manual read states
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> DeleteAsync(DeleteVolumeCommand command, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        if (volume.IsDeleted)
        {
            return SyncCommandOutcome.Applied();
        }

        await _orderItemUpdater.RemoveItemsAsync([volume.Id], cancellationToken);
        await _readOverrideUpdater.RemoveOverridesAsync([volume.Id], cancellationToken);

        _context.Volumes.Remove(volume);

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Changes the status of a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public Task<SyncCommandOutcome> SetStatusAsync(SetVolumeStatusCommand command, CancellationToken cancellationToken)
    {
        return ChangeStatusAsync(command, command.Status, command.ReceivedAt, cancellationToken);
    }

    /// <summary>
    /// Marks a volume as received
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public Task<SyncCommandOutcome> MarkReceivedAsync(MarkVolumeReceivedCommand command, CancellationToken cancellationToken)
    {
        return ChangeStatusAsync(command, VolumeStatus.Received, command.ReceivedAt, cancellationToken);
    }

    /// <summary>
    /// Assigns, replaces or removes the cover of a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> SetCoverAsync(SetVolumeCoverCommand command, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        if (command.CoverImageId != null
            && await _context.CoverImages.AnyAsync(image => image.Id == command.CoverImageId, cancellationToken) == false)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.CoverNotFound);
        }

        volume.CoverImageId = command.CoverImageId;

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Changes the status of a volume. A receipt delivers the open order item that was added first, and changing the volume back to
    /// ordered reopens this item
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="status">New status</param>
    /// <param name="receivedAt">Point in time of the receipt according to the client, or <see langword="null"/> to use the current one</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    private async Task<SyncCommandOutcome> ChangeStatusAsync(SyncCommand command, VolumeStatus status, DateTimeOffset? receivedAt, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        // Receipt and delivery need the same point in time, because it identifies the item to reopen.
        var changedAt = GetChangedAt(receivedAt);

        if (volume.Status != VolumeStatus.Received && status == VolumeStatus.Received)
        {
            await _orderItemUpdater.DeliverOpenItemAsync(volume.Id, changedAt, cancellationToken);
        }
        else if (volume.Status == VolumeStatus.Received && status == VolumeStatus.Ordered && volume.ReceivedAt is { } lastReceivedAt)
        {
            await _orderItemUpdater.ReopenItemAsync(volume.Id, lastReceivedAt, cancellationToken);
        }

        volume.ReceivedAt = VolumeReceipt.GetReceivedAt(volume.Status, volume.ReceivedAt, status, changedAt);
        volume.Status = status;

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Gets the point in time of a status change
    /// </summary>
    /// <param name="receivedAt">Point in time of the receipt according to the client, or <see langword="null"/> if it is unknown</param>
    /// <returns>The point in time in UTC, which is never in the future, because the clock of a device can be fast</returns>
    private DateTimeOffset GetChangedAt(DateTimeOffset? receivedAt)
    {
        var now = _timeProvider.GetUtcNow();

        return receivedAt < now
                   ? receivedAt.Value.ToUniversalTime()
                   : now;
    }

    /// <summary>
    /// Checks whether another volume that is not deleted has the ISBN of a command
    /// </summary>
    /// <param name="command">Command carrying the ISBN</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="true"/> if the ISBN is already used</returns>
    private async Task<bool> IsIsbnUsedByOtherVolumeAsync(VolumeDataCommand command, CancellationToken cancellationToken)
    {
        return command.Isbn != null
               && await _context.Volumes.AnyAsync(volume => volume.Isbn == command.Isbn && volume.Id != command.EntityId, cancellationToken);
    }

    #endregion // Methods
}