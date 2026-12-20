using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Health;

namespace Tsundoku.Server.Tests.Infrastructure.Health;

/// <summary>
/// Tests the registration of the health checks
/// </summary>
public sealed class HealthCheckRegistrationTests
{
    #region Methods

    /// <summary>
    /// The database check reports unhealthy after a timeout instead of blocking the health endpoint
    /// </summary>
    [Fact]
    public void DatabaseCheckHasTimeout()
    {
        var services = new ServiceCollection();

        services.AddTsundokuHealthChecks();

        using (var serviceProvider = services.BuildServiceProvider())
        {
            var registrations = serviceProvider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
            var database = Assert.Single(registrations, registration => registration.Name == HealthCheckExtensions.DatabaseCheckName);

            Assert.Equal(HealthCheckExtensions.DatabaseCheckTimeout, database.Timeout);
        }
    }

    #endregion // Methods
}