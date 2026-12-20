using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;

namespace Tsundoku.Server.Tests.Data.TestModel;

/// <summary>
/// Context extending the application model by a synchronized entity that owns another type
/// </summary>
public sealed class OwnedTypeTestDbContext : TsundokuDbContext
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OwnedTypeTestDbContext"/> class
    /// </summary>
    /// <param name="options">Options of the context</param>
    public OwnedTypeTestDbContext(DbContextOptions<TsundokuDbContext> options)
        : base(options)
    {
    }

    #endregion // Constructor

    #region DbContext

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TestOwner>()
                    .OwnsOne(owner => owner.Value);

        base.OnModelCreating(modelBuilder);
    }

    #endregion // DbContext
}