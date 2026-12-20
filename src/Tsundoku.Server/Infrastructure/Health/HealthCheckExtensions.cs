using Microsoft.Extensions.Diagnostics.HealthChecks;

using Tsundoku.Data;

namespace Tsundoku.Server.Infrastructure.Health;

/// <summary>
/// Extension methods to register and expose the health checks
/// </summary>
public static class HealthCheckExtensions
{
    #region Constants

    /// <summary>
    /// Path of the health endpoint
    /// </summary>
    public const string Path = "/health";

    /// <summary>
    /// Name of the database check
    /// </summary>
    public const string DatabaseCheckName = "database";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Time after which the database check reports the database as unhealthy
    /// </summary>
    public static TimeSpan DatabaseCheckTimeout { get; } = TimeSpan.FromSeconds(5);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Registers the liveness check and the database check
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
                .AddCheck("self", () => HealthCheckResult.Healthy())
                .AddDbContextCheck<TsundokuDbContext>(DatabaseCheckName);

        services.Configure<HealthCheckServiceOptions>(options =>
                                                      {
                                                          foreach (var registration in options.Registrations.Where(registration => registration.Name == DatabaseCheckName))
                                                          {
                                                              registration.Timeout = DatabaseCheckTimeout;
                                                          }
                                                      });

        return services;
    }

    /// <summary>
    /// Maps the anonymous health endpoint
    /// </summary>
    /// <param name="endpoints">Endpoint route builder</param>
    /// <returns>The endpoint convention builder</returns>
    public static IEndpointConventionBuilder MapTsundokuHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapHealthChecks(Path)
                        .AllowAnonymous();
    }

    #endregion // Methods
}