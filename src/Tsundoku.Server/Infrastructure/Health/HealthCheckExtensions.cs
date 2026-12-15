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

    #endregion // Constants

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
                .AddDbContextCheck<TsundokuDbContext>("database");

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