using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Tsundoku.Data;

/// <summary>
/// Creates <see cref="TsundokuDbContext"/> instances for the Entity Framework Core design-time tools
/// </summary>
/// <remarks>
/// Creating migrations does not require a database connection, so the connection string only names the provider defaults.
/// </remarks>
public sealed class TsundokuDbContextFactory : IDesignTimeDbContextFactory<TsundokuDbContext>
{
    #region Constants

    /// <summary>
    /// Connection string used at design time
    /// </summary>
    private const string DesignTimeConnectionString = "Host=localhost;Database=tsundoku";

    #endregion // Constants

    #region IDesignTimeDbContextFactory

    /// <inheritdoc/>
    public TsundokuDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<TsundokuDbContext>();

        builder.UseTsundokuDatabase(DesignTimeConnectionString);

        return new TsundokuDbContext(builder.Options);
    }

    #endregion // IDesignTimeDbContextFactory
}