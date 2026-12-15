using System.Linq.Expressions;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;

namespace Tsundoku.Data;

/// <summary>
/// Database context of the application
/// </summary>
public class TsundokuDbContext : DbContext, IDataProtectionKeyContext
{
    #region Constants

    /// <summary>
    /// Name of the PostgreSQL sequence providing <see cref="EntityBase.ChangeSequence"/>
    /// </summary>
    public const string ChangeSequenceName = "change_sequence";

    /// <summary>
    /// Name of the global query filter that hides soft-deleted entities
    /// </summary>
    public const string SoftDeleteFilter = "SoftDelete";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="TsundokuDbContext"/> class
    /// </summary>
    /// <param name="options">Options of the context</param>
    public TsundokuDbContext(DbContextOptions<TsundokuDbContext> options)
        : base(options)
    {
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Users of the application
    /// </summary>
    public DbSet<AppUser> AppUsers => Set<AppUser>();

    /// <summary>
    /// Settings of the application
    /// </summary>
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Applies the configuration shared by every entity derived from <see cref="EntityBase"/>
    /// </summary>
    /// <param name="builder">Builder of the entity type</param>
    private static void ConfigureEntityBase(EntityTypeBuilder builder)
    {
        builder.Property(nameof(EntityBase.Id))
               .HasValueGenerator<UuidV7ValueGenerator>();

        builder.Property(nameof(EntityBase.Version))
               .IsConcurrencyToken();

        builder.HasIndex(nameof(EntityBase.ChangeSequence));

        var entity = Expression.Parameter(builder.Metadata.ClrType, "entity");
        var isNotDeleted = Expression.Equal(Expression.Property(entity, nameof(EntityBase.IsDeleted)), Expression.Constant(false));

        builder.HasQueryFilter(SoftDeleteFilter, Expression.Lambda(isNotDeleted, entity));
    }

    #endregion // Methods

    #region DbContext

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasSequence<long>(ChangeSequenceName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TsundokuDbContext).Assembly);

        var entityTypes = modelBuilder.Model
                                      .GetEntityTypes()
                                      .Where(entityType => entityType.BaseType == null
                                                           && entityType.ClrType.IsAssignableTo(typeof(EntityBase)))
                                      .ToList();

        foreach (var entityType in entityTypes)
        {
            ConfigureEntityBase(modelBuilder.Entity(entityType.ClrType));
        }
    }

    #endregion // DbContext

    #region IDataProtectionKeyContext

    /// <inheritdoc/>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    #endregion // IDataProtectionKeyContext
}