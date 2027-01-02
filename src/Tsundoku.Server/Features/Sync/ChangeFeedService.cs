using System.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Features.Sync;

/// <summary>
/// Provides the changes of the collection since a cursor
/// </summary>
/// <remarks>
/// The feed contains series, editions, volumes, orders, order items, the reading progress, the manual read states and the unresolved scans of
/// all users, and the users themselves, of whom only the name and the avatar are returned. Cover images are synchronized entities as well, but they are not part
/// of the feed because of their data. Every response also carries the configured time zone, which is the only setting returned to clients.
/// </remarks>
public sealed class ChangeFeedService
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    /// <summary>
    /// General settings containing the time zone
    /// </summary>
    private readonly IOptionsMonitor<GeneralOptions> _generalOptions;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeFeedService"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="generalOptions">General settings containing the time zone</param>
    public ChangeFeedService(TsundokuDbContext context, IOptionsMonitor<GeneralOptions> generalOptions)
    {
        _context = context;
        _generalOptions = generalOptions;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the entities changed since a cursor, including deleted ones
    /// </summary>
    /// <param name="since">Cursor returned by the last call, or <c>0</c> to get the whole collection</param>
    /// <param name="databaseId">Identifier of the database returned by the last call, or <see langword="null"/> if it is not known</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The changed entities, the new cursor, the database it belongs to and the configured time zone</returns>
    /// <remarks>
    /// <para>
    /// After a backup was restored, the cursor of a client belongs to changes the database does not know. The whole collection is then
    /// returned instead. This is the case if the cursor comes from another database, or if the change sequence has not reached it yet, which
    /// also covers a database whose files were set back.
    /// </para>
    /// <para>
    /// All queries read the same snapshot. Otherwise a series and its volume committed between two queries could return only the
    /// volume, and the new cursor would skip the series.
    /// </para>
    /// </remarks>
    public async Task<SyncChangesResponse> GetChangesAsync(long since, string? databaseId, CancellationToken cancellationToken = default)
    {
        await using (await _context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken))
        {
            var position = await _context.Database.GetChangeHistoryPositionAsync(cancellationToken);

            if (since > position.LastSequence
                || (databaseId != null && databaseId != position.DatabaseId))
            {
                since = 0;
            }

            var series = await GetChangedAsync(_context.Series, since, cancellationToken);
            var editions = await GetChangedAsync(_context.Editions, since, cancellationToken);
            var volumes = await GetChangedAsync(_context.Volumes, since, cancellationToken);
            var orders = await GetChangedAsync(_context.Orders, since, cancellationToken);
            var orderItems = await GetChangedAsync(_context.OrderItems, since, cancellationToken);
            var readingProgress = await GetChangedAsync(_context.ReadingProgress, since, cancellationToken);
            var readOverrides = await GetChangedAsync(_context.VolumeReadOverrides, since, cancellationToken);
            var unresolvedScans = await GetChangedAsync(_context.UnresolvedScans, since, cancellationToken);
            var users = await GetChangedAsync(_context.AppUsers, since, cancellationToken);

            var cursor = series.Concat<EntityBase>(editions)
                               .Concat(volumes)
                               .Concat(orders)
                               .Concat(orderItems)
                               .Concat(readingProgress)
                               .Concat(readOverrides)
                               .Concat(unresolvedScans)
                               .Concat(users)
                               .Select(entity => entity.ChangeSequence)
                               .Append(since)
                               .Max();

            return new SyncChangesResponse
                   {
                       Series = series.ConvertAll(SyncDtoMapper.ToDto),
                       Editions = editions.ConvertAll(SyncDtoMapper.ToDto),
                       Volumes = volumes.ConvertAll(SyncDtoMapper.ToDto),
                       Orders = orders.ConvertAll(SyncDtoMapper.ToDto),
                       OrderItems = orderItems.ConvertAll(SyncDtoMapper.ToDto),
                       ReadingProgress = readingProgress.ConvertAll(SyncDtoMapper.ToDto),
                       VolumeReadOverrides = readOverrides.ConvertAll(SyncDtoMapper.ToDto),
                       UnresolvedScans = unresolvedScans.ConvertAll(SyncDtoMapper.ToDto),
                       Users = users.ConvertAll(SyncDtoMapper.ToDto),
                       Cursor = cursor,
                       DatabaseId = position.DatabaseId,
                       IsComplete = since == 0,
                       TimeZone = _generalOptions.CurrentValue.TimeZone
                   };
        }
    }

    /// <summary>
    /// Gets the changed entities of one type
    /// </summary>
    /// <typeparam name="TEntity">Type of the entities</typeparam>
    /// <param name="entities">Entities</param>
    /// <param name="since">Cursor</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The changed entities in the order of their changes</returns>
    private static Task<List<TEntity>> GetChangedAsync<TEntity>(IQueryable<TEntity> entities, long since, CancellationToken cancellationToken)
        where TEntity : EntityBase
    {
        return entities.AsNoTracking()
                       .IncludingDeleted()
                       .Where(entity => entity.ChangeSequence > since)
                       .OrderBy(entity => entity.ChangeSequence)
                       .ToListAsync(cancellationToken);
    }

    #endregion // Methods
}