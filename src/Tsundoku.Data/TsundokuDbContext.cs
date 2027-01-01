using System.Linq.Expressions;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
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

    /// <summary>
    /// Series of the collection
    /// </summary>
    public DbSet<Series> Series => Set<Series>();

    /// <summary>
    /// Editions of the series
    /// </summary>
    public DbSet<Edition> Editions => Set<Edition>();

    /// <summary>
    /// Volumes of the editions
    /// </summary>
    public DbSet<Volume> Volumes => Set<Volume>();

    /// <summary>
    /// Cover images of series and volumes, and avatars of users
    /// </summary>
    public DbSet<CoverImage> CoverImages => Set<CoverImage>();

    /// <summary>
    /// Orders of volumes
    /// </summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>
    /// Items of the orders
    /// </summary>
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    /// <summary>
    /// Reading progress of the users
    /// </summary>
    public DbSet<ReadingProgress> ReadingProgress => Set<ReadingProgress>();

    /// <summary>
    /// Read states of volumes the users have set manually
    /// </summary>
    public DbSet<VolumeReadOverride> VolumeReadOverrides => Set<VolumeReadOverride>();

    /// <summary>
    /// Scanned ISBNs that were not known at the scan
    /// </summary>
    public DbSet<UnresolvedScan> UnresolvedScans => Set<UnresolvedScan>();

    /// <summary>
    /// Commands that have already been applied
    /// </summary>
    public DbSet<CommandLog> CommandLogs => Set<CommandLog>();

    /// <summary>
    /// Cached metadata of ISBNs
    /// </summary>
    public DbSet<MetadataCacheEntry> MetadataCacheEntries => Set<MetadataCacheEntry>();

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

        builder.Property(nameof(EntityBase.ChangeSequence))
               .ValueGeneratedOnAddOrUpdate();

        builder.HasIndex(nameof(EntityBase.ChangeSequence));

        var entity = Expression.Parameter(builder.Metadata.ClrType, "entity");
        var isNotDeleted = Expression.Equal(Expression.Property(entity, nameof(EntityBase.IsDeleted)), Expression.Constant(false));

        builder.HasQueryFilter(SoftDeleteFilter, Expression.Lambda(isNotDeleted, entity));
    }

    /// <summary>
    /// Ensures that soft deletes of entities derived from <see cref="EntityBase"/> leave related entities untouched
    /// </summary>
    /// <param name="model">Model being built</param>
    /// <remarks>
    /// Entity Framework Core applies delete behaviors as soon as an entity is marked as deleted, before the
    /// <see cref="VersioningInterceptor"/> converts the delete into a soft delete. Cascading deletes or nulling foreign keys
    /// would therefore change dependents of a tombstone. Relationships with a synchronized principal use
    /// <see cref="DeleteBehavior.ClientNoAction"/>, and owned types, which are always deleted with their owner, are not allowed.
    /// </remarks>
    private static void ConfigureSynchronizedRelationships(IMutableModel model)
    {
        foreach (var entityType in model.GetEntityTypes())
        {
            if (entityType.IsOwned())
            {
                var owner = entityType.FindOwnership()?.PrincipalEntityType;

                if (entityType.ClrType.IsAssignableTo(typeof(EntityBase))
                    || owner?.ClrType.IsAssignableTo(typeof(EntityBase)) == true)
                {
                    throw new InvalidOperationException($"The owned type '{entityType.DisplayName()}' is not allowed: entities derived from '{nameof(EntityBase)}' must not own other types or be owned.");
                }
            }

            foreach (var foreignKey in entityType.GetDeclaredForeignKeys())
            {
                if (foreignKey.PrincipalEntityType.ClrType.IsAssignableTo(typeof(EntityBase)))
                {
                    foreignKey.DeleteBehavior = DeleteBehavior.ClientNoAction;
                }
            }
        }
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

        ConfigureSynchronizedRelationships(modelBuilder.Model);
    }

    #endregion // DbContext

    #region IDataProtectionKeyContext

    /// <inheritdoc/>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    #endregion // IDataProtectionKeyContext
}