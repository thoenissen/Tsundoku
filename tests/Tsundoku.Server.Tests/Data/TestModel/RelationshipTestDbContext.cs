using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;

namespace Tsundoku.Server.Tests.Data.TestModel;

/// <summary>
/// Context extending the application model by relationships between synchronized entities
/// </summary>
/// <remarks>
/// The relationships are configured to cascade, so the tests verify that the context overrides the delete behavior.
/// </remarks>
public sealed class RelationshipTestDbContext : TsundokuDbContext
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="RelationshipTestDbContext"/> class
    /// </summary>
    /// <param name="options">Options of the context</param>
    public RelationshipTestDbContext(DbContextOptions<TsundokuDbContext> options)
        : base(options)
    {
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Parents
    /// </summary>
    public DbSet<TestParent> Parents => Set<TestParent>();

    /// <summary>
    /// Children
    /// </summary>
    public DbSet<TestChild> Children => Set<TestChild>();

    #endregion // Properties

    #region DbContext

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TestChild>()
                    .HasOne<TestParent>()
                    .WithMany()
                    .HasForeignKey(child => child.RequiredParentId)
                    .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TestChild>()
                    .HasOne<TestParent>()
                    .WithMany()
                    .HasForeignKey(child => child.OptionalParentId)
                    .OnDelete(DeleteBehavior.SetNull);

        base.OnModelCreating(modelBuilder);
    }

    #endregion // DbContext
}