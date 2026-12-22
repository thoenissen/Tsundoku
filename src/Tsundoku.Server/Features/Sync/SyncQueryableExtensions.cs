using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;

namespace Tsundoku.Server.Features.Sync;

/// <summary>
/// Queries of synchronized entities that include the deleted ones
/// </summary>
public static class SyncQueryableExtensions
{
    #region Methods

    /// <summary>
    /// Includes deleted entities in a query
    /// </summary>
    /// <typeparam name="TEntity">Type of the entities</typeparam>
    /// <param name="entities">Entities</param>
    /// <returns>The query</returns>
    public static IQueryable<TEntity> IncludingDeleted<TEntity>(this IQueryable<TEntity> entities)
        where TEntity : EntityBase
    {
        return entities.IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter]);
    }

    /// <summary>
    /// Finds an entity by its identifier, including a deleted one
    /// </summary>
    /// <typeparam name="TEntity">Type of the entity</typeparam>
    /// <param name="entities">Entities</param>
    /// <param name="id">Identifier of the entity</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The entity, or <see langword="null"/> if it does not exist</returns>
    public static Task<TEntity?> FindIncludingDeletedAsync<TEntity>(this IQueryable<TEntity> entities, Guid id, CancellationToken cancellationToken)
        where TEntity : EntityBase
    {
        return entities.IncludingDeleted()
                       .SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken);
    }

    #endregion // Methods
}