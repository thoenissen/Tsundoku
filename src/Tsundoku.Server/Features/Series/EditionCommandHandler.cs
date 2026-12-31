using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.Orders;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Features.Series;

/// <summary>
/// Applies the commands of editions to the tracked entities
/// </summary>
/// <remarks>
/// The <see cref="SyncCommandExecutor"/> validates the commands, serializes them with every other writer and saves the changes.
/// </remarks>
public sealed class EditionCommandHandler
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

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="EditionCommandHandler"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="orderItemUpdater">Adapts the order items of the volumes</param>
    /// <param name="readOverrideUpdater">Adapts the manual read states of the volumes</param>
    public EditionCommandHandler(TsundokuDbContext context, OrderItemUpdater orderItemUpdater, VolumeReadOverrideUpdater readOverrideUpdater)
    {
        _context = context;
        _orderItemUpdater = orderItemUpdater;
        _readOverrideUpdater = readOverrideUpdater;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates an edition
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> CreateAsync(CreateEditionCommand command, CancellationToken cancellationToken)
    {
        if (await _context.Editions.FindIncludingDeletedAsync(command.EntityId, cancellationToken) != null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        var series = await _context.Series.FindIncludingDeletedAsync(command.SeriesId, cancellationToken);

        if (series == null || series.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(series);
        }

        _context.Editions.Add(new Edition
                              {
                                  Id = command.EntityId,
                                  SeriesId = command.SeriesId,
                                  Name = command.Name,
                                  Language = command.Language,
                                  Publisher = command.Publisher,
                                  IsSpecialEdition = command.IsSpecialEdition
                              });

        return SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Replaces the editable values of an edition
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> UpdateAsync(UpdateEditionCommand command, CancellationToken cancellationToken)
    {
        var edition = await _context.Editions.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (edition == null || edition.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(edition);
        }

        edition.Name = command.Name;
        edition.Language = command.Language;
        edition.Publisher = command.Publisher;
        edition.IsSpecialEdition = command.IsSpecialEdition;

        return SyncCommandOutcome.Changed(command, edition);
    }

    /// <summary>
    /// Deletes an edition with its volumes, their order items and their manual read states
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> DeleteAsync(DeleteEditionCommand command, CancellationToken cancellationToken)
    {
        var edition = await _context.Editions.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (edition == null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        if (edition.IsDeleted)
        {
            return SyncCommandOutcome.Applied();
        }

        var volumes = await _context.Volumes
                                    .Where(volume => volume.EditionId == edition.Id)
                                    .ToListAsync(cancellationToken);

        var volumeIds = volumes.ConvertAll(volume => volume.Id);

        await _orderItemUpdater.RemoveItemsAsync(volumeIds, cancellationToken);
        await _readOverrideUpdater.RemoveOverridesAsync(volumeIds, cancellationToken);

        _context.Volumes.RemoveRange(volumes);
        _context.Editions.Remove(edition);

        return SyncCommandOutcome.Changed(command, edition);
    }

    #endregion // Methods
}