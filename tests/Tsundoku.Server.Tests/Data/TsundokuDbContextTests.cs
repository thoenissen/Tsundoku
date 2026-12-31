using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Tests.Data.TestModel;

namespace Tsundoku.Server.Tests.Data;

/// <summary>
/// Tests the model of <see cref="TsundokuDbContext"/>
/// </summary>
public sealed class TsundokuDbContextTests
{
    #region Methods

    /// <summary>
    /// The migrations cover every change of the model
    /// </summary>
    [Fact]
    public void MigrationsMatchModel()
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            Assert.False(context.Database.HasPendingModelChanges());
        }
    }

    /// <summary>
    /// The model uses snake_case names
    /// </summary>
    [Fact]
    public void ModelUsesSnakeCaseNames()
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            var entityType = context.Model.FindEntityType(typeof(AppUser));

            Assert.NotNull(entityType);
            Assert.Equal("app_users", entityType.GetTableName());
            Assert.Equal("keycloak_subject", entityType.FindProperty(nameof(AppUser.KeycloakSubject))?.GetColumnName());
        }
    }

    /// <summary>
    /// Every entity derived from <see cref="EntityBase"/> uses optimistic concurrency and hides tombstones
    /// </summary>
    [Fact]
    public void EntityBaseTypesAreVersionedAndSoftDeleted()
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            var entityTypes = context.Model
                                     .GetEntityTypes()
                                     .Where(entityType => entityType.ClrType.IsAssignableTo(typeof(EntityBase)))
                                     .ToList();

            Assert.NotEmpty(entityTypes);
            Assert.All(entityTypes,
                       entityType =>
                       {
                           Assert.True(entityType.FindProperty(nameof(EntityBase.Version))?.IsConcurrencyToken);
                           Assert.NotNull(entityType.FindDeclaredQueryFilter(TsundokuDbContext.SoftDeleteFilter));
                       });
        }
    }

    /// <summary>
    /// <see cref="EntityBase.ChangeSequence"/> is assigned by the database on every save and never written by the application
    /// </summary>
    [Fact]
    public void ChangeSequenceIsGeneratedByDatabase()
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            var properties = GetSynchronizedEntityTypes(context.Model).Select(entityType => entityType.FindProperty(nameof(EntityBase.ChangeSequence)))
                                                                      .ToList();

            Assert.NotEmpty(properties);
            Assert.All(properties,
                       property =>
                       {
                           Assert.NotNull(property);
                           Assert.Equal(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);
                           Assert.Equal(PropertySaveBehavior.Ignore, property.GetBeforeSaveBehavior());
                           Assert.Equal(PropertySaveBehavior.Ignore, property.GetAfterSaveBehavior());
                       });
        }
    }

    /// <summary>
    /// Entities derived from <see cref="EntityBase"/> neither own other types nor are owned
    /// </summary>
    [Fact]
    public void SynchronizedEntitiesDoNotOwnTypes()
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            var ownedTypes = context.Model
                                    .GetEntityTypes()
                                    .Where(entityType => entityType.IsOwned())
                                    .Where(entityType => entityType.ClrType.IsAssignableTo(typeof(EntityBase))
                                                         || entityType.FindOwnership()?.PrincipalEntityType.ClrType.IsAssignableTo(typeof(EntityBase)) == true)
                                    .Select(entityType => entityType.DisplayName())
                                    .ToList();

            Assert.Empty(ownedTypes);
        }
    }

    /// <summary>
    /// Relationships with a principal derived from <see cref="EntityBase"/> never cascade, so a soft delete leaves the dependents untouched
    /// </summary>
    [Fact]
    public void RelationshipsWithSynchronizedPrincipalDoNotCascade()
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            AssertRelationshipsDoNotCascade(context.Model);
        }
    }

    /// <summary>
    /// Delete behaviors configured for relationships with a synchronized principal are overridden
    /// </summary>
    [Fact]
    public void ConfiguredCascadeIsOverridden()
    {
        using (var context = new RelationshipTestDbContext(CreateOptions()))
        {
            var foreignKeys = context.Model
                                     .FindEntityType(typeof(TestChild))
                                     ?.GetForeignKeys()
                                     .ToList();

            Assert.NotNull(foreignKeys);
            Assert.Equal(2, foreignKeys.Count);

            AssertRelationshipsDoNotCascade(context.Model);
        }
    }

    /// <summary>
    /// Deleting a synchronized principal neither deletes its tracked dependents nor clears their foreign keys
    /// </summary>
    [Fact]
    public void DeletingPrincipalLeavesTrackedDependentsUntouched()
    {
        using (var context = new RelationshipTestDbContext(CreateOptions()))
        {
            var parent = new TestParent
                         {
                             Id = Guid.CreateVersion7(),
                             Name = "Parent"
                         };

            var child = new TestChild
                        {
                            Id = Guid.CreateVersion7(),
                            RequiredParentId = parent.Id,
                            OptionalParentId = parent.Id
                        };

            context.Parents.Attach(parent);
            context.Children.Attach(child);

            context.Parents.Remove(parent);
            context.ChangeTracker.DetectChanges();

            Assert.Equal(EntityState.Unchanged, context.Entry(child).State);
            Assert.Equal(parent.Id, child.RequiredParentId);
            Assert.Equal(parent.Id, child.OptionalParentId);
        }
    }

    /// <summary>
    /// A synchronized entity that owns another type is rejected when the model is built
    /// </summary>
    [Fact]
    public void OwnedTypeOfSynchronizedEntityIsRejected()
    {
        using (var context = new OwnedTypeTestDbContext(CreateOptions()))
        {
            var exception = Assert.Throws<InvalidOperationException>(() => context.Model);

            Assert.Contains(nameof(TestOwnedValue), exception.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The ISBN is unique among the volumes that have one and are not deleted
    /// </summary>
    [Fact]
    public void IsbnIndexIsUniqueAndFiltered()
    {
        AssertUniqueIndex(typeof(Volume), "isbn IS NOT NULL AND NOT is_deleted", nameof(Volume.Isbn));
    }

    /// <summary>
    /// The AniList media ID is unique among the series that are not deleted
    /// </summary>
    [Fact]
    public void AniListMediaIdIndexIsUniqueAndFiltered()
    {
        AssertUniqueIndex(typeof(Series), "NOT is_deleted", nameof(Series.AniListMediaId));
    }

    /// <summary>
    /// A user has one reading progress per medium, not counting deleted ones
    /// </summary>
    [Fact]
    public void ReadingProgressIndexIsUniqueAndFiltered()
    {
        AssertUniqueIndex(typeof(ReadingProgress), "NOT is_deleted", nameof(ReadingProgress.UserId), nameof(ReadingProgress.AniListMediaId));
    }

    /// <summary>
    /// A user has one manual read state per volume, not counting deleted ones
    /// </summary>
    [Fact]
    public void VolumeReadOverrideIndexIsUniqueAndFiltered()
    {
        AssertUniqueIndex(typeof(VolumeReadOverride), "NOT is_deleted", nameof(VolumeReadOverride.UserId), nameof(VolumeReadOverride.VolumeId));
    }

    /// <summary>
    /// Enums are stored as text, so reordering their members does not change the meaning of stored rows
    /// </summary>
    [Fact]
    public void EnumsOfSynchronizedEntitiesAreStoredAsText()
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            var properties = GetSynchronizedEntityTypes(context.Model).SelectMany(entityType => entityType.GetProperties())
                                                                      .Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType).IsEnum)
                                                                      .ToList();

            Assert.NotEmpty(properties);
            Assert.All(properties, property => Assert.Equal(typeof(string), property.GetTypeMapping().Converter?.ProviderClrType));
        }
    }

    /// <summary>
    /// Creates options of a context that is not connected to a database
    /// </summary>
    /// <returns>The options</returns>
    private static DbContextOptions<TsundokuDbContext> CreateOptions()
    {
        var builder = new DbContextOptionsBuilder<TsundokuDbContext>();

        builder.UseTsundokuDatabase("Host=localhost;Database=tsundoku");

        return builder.Options;
    }

    /// <summary>
    /// Gets the root entity types derived from <see cref="EntityBase"/>
    /// </summary>
    /// <param name="model">Model of the context</param>
    /// <returns>The entity types</returns>
    private static List<IEntityType> GetSynchronizedEntityTypes(IModel model)
    {
        return model.GetEntityTypes()
                    .Where(entityType => entityType.BaseType == null
                                         && entityType.ClrType.IsAssignableTo(typeof(EntityBase)))
                    .ToList();
    }

    /// <summary>
    /// Asserts that properties have a unique index with a filter
    /// </summary>
    /// <param name="entityType">Type of the entity</param>
    /// <param name="filter">Expected SQL filter of the index</param>
    /// <param name="propertyNames">Names of the indexed properties</param>
    private static void AssertUniqueIndex(Type entityType, string filter, params string[] propertyNames)
    {
        using (var context = new TsundokuDbContextFactory().CreateDbContext([]))
        {
            // The runtime model does not carry index filters
            var index = context.GetService<IDesignTimeModel>()
                               .Model
                               .FindEntityType(entityType)
                               ?.GetIndexes()
                               .SingleOrDefault(entry => entry.Properties.Select(property => property.Name).SequenceEqual(propertyNames));

            Assert.NotNull(index);
            Assert.True(index.IsUnique);
            Assert.Equal(filter, index.GetFilter());
        }
    }

    /// <summary>
    /// Asserts that no relationship with a synchronized principal deletes or changes its dependents
    /// </summary>
    /// <param name="model">Model of the context</param>
    private static void AssertRelationshipsDoNotCascade(IModel model)
    {
        var foreignKeys = model.GetEntityTypes()
                               .SelectMany(entityType => entityType.GetDeclaredForeignKeys())
                               .Where(foreignKey => foreignKey.PrincipalEntityType.ClrType.IsAssignableTo(typeof(EntityBase)))
                               .ToList();

        Assert.All(foreignKeys, foreignKey => Assert.Equal(DeleteBehavior.ClientNoAction, foreignKey.DeleteBehavior));
    }

    #endregion // Methods
}