using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Tsundoku.Data;
using Tsundoku.Data.Versioning;

namespace Tsundoku.Server.Infrastructure.Database;

/// <summary>
/// Extension methods of <see cref="IServiceCollection"/> to register the database
/// </summary>
public static class DatabaseServiceCollectionExtensions
{
    #region Constants

    /// <summary>
    /// Name of the connection string of the application database
    /// </summary>
    public const string ConnectionStringName = "Database";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Registers <see cref="TsundokuDbContext"/> and the services maintaining the common entity fields
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuDatabase(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IAuditUserProvider, SystemAuditUserProvider>();
        services.TryAddScoped<VersioningInterceptor>();
        services.TryAddSingleton(new DatabaseStartupRetryOptions());
        services.TryAddSingleton<DatabaseStartupRetry>();

        services.AddDbContext<TsundokuDbContext>((serviceProvider, options) =>
                                                 {
                                                     var connectionString = serviceProvider.GetRequiredService<IConfiguration>()
                                                                                           .GetConnectionString(ConnectionStringName);

                                                     if (string.IsNullOrWhiteSpace(connectionString))
                                                     {
                                                         throw new InvalidOperationException($"The connection string '{ConnectionStringName}' is not configured. Set the environment variable 'ConnectionStrings__{ConnectionStringName}'.");
                                                     }

                                                     options.UseTsundokuDatabase(connectionString)
                                                            .AddInterceptors(serviceProvider.GetRequiredService<VersioningInterceptor>());
                                                 });

        return services;
    }

    #endregion // Methods
}