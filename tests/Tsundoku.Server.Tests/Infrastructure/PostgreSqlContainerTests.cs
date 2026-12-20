using Testcontainers.PostgreSql;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// Tests that integration tests can run against a PostgreSQL container
/// </summary>
[Trait("Category", "Integration")]
public sealed class PostgreSqlContainerTests : IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// PostgreSQL container used by the tests
    /// </summary>
    private readonly PostgreSqlContainer _container;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlContainerTests"/> class
    /// </summary>
    public PostgreSqlContainerTests()
    {
        _container = new PostgreSqlBuilder(PostgreSqlFixture.Image).Build();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The started container executes SQL statements
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ContainerExecutesQueries()
    {
        var result = await _container.ExecScriptAsync("SELECT 1;", TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync(TestContext.Current.CancellationToken);
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    #endregion // IAsyncDisposable
}