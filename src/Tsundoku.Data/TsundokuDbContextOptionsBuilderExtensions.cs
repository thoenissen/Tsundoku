using Microsoft.EntityFrameworkCore;

namespace Tsundoku.Data;

/// <summary>
/// Extension methods of <see cref="DbContextOptionsBuilder"/> to configure <see cref="TsundokuDbContext"/>
/// </summary>
public static class TsundokuDbContextOptionsBuilderExtensions
{
    #region Methods

    /// <summary>
    /// Configures the context for the PostgreSQL database of the application
    /// </summary>
    /// <param name="builder">Options builder</param>
    /// <param name="connectionString">Connection string of the database</param>
    /// <returns>The options builder</returns>
    public static DbContextOptionsBuilder UseTsundokuDatabase(this DbContextOptionsBuilder builder, string connectionString)
    {
        return builder.UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(TsundokuDbContext).Assembly.GetName().Name))
                      .UseSnakeCaseNamingConvention();
    }

    #endregion // Methods
}