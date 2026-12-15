using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Versioning;

/// <summary>
/// Maintains the common fields of <see cref="EntityBase"/> on every save and converts deletes into soft deletes
/// </summary>
public sealed class VersioningInterceptor : SaveChangesInterceptor
{
    #region Constants

    /// <summary>
    /// Query that reserves the given number of values from the change sequence
    /// </summary>
    private const string NextChangeSequencesSql = "SELECT nextval('" + TsundokuDbContext.ChangeSequenceName + "') AS \"Value\" FROM generate_series(1, {0})";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Provides the point in time of a change
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Provides the user making a change
    /// </summary>
    private readonly IAuditUserProvider _auditUserProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VersioningInterceptor"/> class
    /// </summary>
    /// <param name="timeProvider">Provides the point in time of a change</param>
    /// <param name="auditUserProvider">Provides the user making a change</param>
    public VersioningInterceptor(TimeProvider timeProvider, IAuditUserProvider auditUserProvider)
    {
        _timeProvider = timeProvider;
        _auditUserProvider = auditUserProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the entries of all added, modified and deleted entities
    /// </summary>
    /// <param name="context">Context being saved</param>
    /// <returns>Changed entries</returns>
    private static List<EntityEntry<EntityBase>> GetChangedEntries(DbContext context)
    {
        return context.ChangeTracker
                      .Entries<EntityBase>()
                      .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                      .ToList();
    }

    /// <summary>
    /// Updates the common fields of the changed entities and converts deletes into soft deletes
    /// </summary>
    /// <param name="entries">Changed entries</param>
    /// <param name="changeSequences">Reserved values of the change sequence, one per entry</param>
    private void ApplyChanges(List<EntityEntry<EntityBase>> entries, List<long> changeSequences)
    {
        var updatedAt = _timeProvider.GetUtcNow();
        var updatedBy = _auditUserProvider.GetCurrentUserId();

        changeSequences.Sort();

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];

            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Property(entity => entity.IsDeleted).CurrentValue = true;
            }

            var version = entry.Property(entity => entity.Version);

            version.CurrentValue = entry.State == EntityState.Added
                                       ? 1
                                       : version.OriginalValue + 1;

            entry.Property(entity => entity.ChangeSequence).CurrentValue = changeSequences[index];
            entry.Property(entity => entity.UpdatedAt).CurrentValue = updatedAt;
            entry.Property(entity => entity.UpdatedBy).CurrentValue = updatedBy;
        }
    }

    #endregion // Methods

    #region SaveChangesInterceptor

    /// <inheritdoc/>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
        {
            var entries = GetChangedEntries(context);

            if (entries.Count > 0)
            {
                var changeSequences = context.Database
                                             .SqlQueryRaw<long>(NextChangeSequencesSql, entries.Count)
                                             .ToList();

                ApplyChanges(entries, changeSequences);
            }
        }

        return base.SavingChanges(eventData, result);
    }

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            var entries = GetChangedEntries(context);

            if (entries.Count > 0)
            {
                var changeSequences = await context.Database
                                                   .SqlQueryRaw<long>(NextChangeSequencesSql, entries.Count)
                                                   .ToListAsync(cancellationToken);

                ApplyChanges(entries, changeSequences);
            }
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    #endregion // SaveChangesInterceptor
}