using System.Net;

namespace Tsundoku.Server.Tests.Infrastructure.Health;

/// <summary>
/// Tests the anonymous health endpoint
/// </summary>
[Trait("Category", "Integration")]
public sealed class HealthCheckTests : IClassFixture<PostgreSqlFixture>
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="HealthCheckTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public HealthCheckTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The health endpoint reports healthy while the database is reachable and unhealthy once it is gone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReportsDatabaseState()
    {
        var connectionString = await _database.CreateDatabaseAsync();

        await using (var factory = new TsundokuApplicationFactory(connectionString))
        {
            using (var client = factory.CreateClient())
            {
                using (var response = await client.GetAsync("/health", TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                }

                await _database.DropDatabaseAsync(connectionString);

                using (var response = await client.GetAsync("/health", TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
                    Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                }
            }
        }
    }

    #endregion // Methods
}