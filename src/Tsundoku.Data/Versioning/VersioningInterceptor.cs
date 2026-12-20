using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Tsundoku.Data.Entities;

namespace Tsundoku.Data.Versioning;

/// <summary>
/// Maintains the common fields of <see cref="EntityBase"/> on every save and converts deletes into soft deletes
/// </summary>
/// <remarks>
/// <see cref="EntityBase.ChangeSequence"/> is not set here but assigned by the database trigger described in <see cref="ChangeSequenceTrigger"/>.
/// </remarks>
public sealed class VersioningInterceptor : SaveChangesInterceptor
{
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
    /// Updates the common fields of a changed entity and converts a delete into a soft delete
    /// </summary>
    /// <param name="entry">Changed entry</param>
    /// <param name="updatedAt">Point in time of the change</param>
    /// <param name="updatedBy">User making the change</param>
    private static void ApplyChange(EntityEntry<EntityBase> entry, DateTimeOffset updatedAt, Guid? updatedBy)
    {
        if (entry.State == EntityState.Deleted)
        {
            entry.State = EntityState.Modified;
            entry.Property(entity => entity.IsDeleted).CurrentValue = true;
        }

        var version = entry.Property(entity => entity.Version);

        version.CurrentValue = entry.State == EntityState.Added
                                   ? 1
                                   : version.OriginalValue + 1;

        entry.Property(entity => entity.UpdatedAt).CurrentValue = updatedAt;
        entry.Property(entity => entity.UpdatedBy).CurrentValue = updatedBy;
    }

    /// <summary>
    /// Updates the common fields of the changed entities and converts deletes into soft deletes
    /// </summary>
    /// <param name="context">Context being saved</param>
    private void ApplyChanges(DbContext context)
    {
        var entries = context.ChangeTracker
                             .Entries<EntityBase>()
                             .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                             .ToList();

        if (entries.Count == 0)
        {
            return;
        }

        var updatedAt = _timeProvider.GetUtcNow();
        var updatedBy = _auditUserProvider.GetCurrentUserId();

        foreach (var entry in entries)
        {
            ApplyChange(entry, updatedAt, updatedBy);
        }
    }

    #endregion // Methods

    #region SaveChangesInterceptor

    /// <inheritdoc/>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
        {
            ApplyChanges(context);
        }

        return base.SavingChanges(eventData, result);
    }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            ApplyChanges(context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    #endregion // SaveChangesInterceptor
}