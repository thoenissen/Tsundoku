using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;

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

    #endregion // Methods
}