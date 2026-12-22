using Npgsql;

using Testcontainers.PostgreSql;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// Runs a PostgreSQL container and creates empty databases in it
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// PostgreSQL image used by the tests
    /// </summary>
    public const string Image = "postgres:19";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// PostgreSQL container
    /// </summary>
    private readonly PostgreSqlContainer _container;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlFixture"/> class
    /// </summary>
    public PostgreSqlFixture()
    {
        _container = new PostgreSqlBuilder(Image).Build();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates an empty database
    /// </summary>
    /// <returns>Connection string of the new database</returns>
    public async Task<string> CreateDatabaseAsync()
    {
        var databaseName = $"tsundoku_{Guid.NewGuid():N}";

        await using (var dataSource = NpgsqlDataSource.Create(_container.GetConnectionString()))
        {
            await using (var command = dataSource.CreateCommand($"CREATE DATABASE {databaseName}"))
            {
                await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }
        }

        var builder = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
                      {
                          Database = databaseName
                      };

        return builder.ConnectionString;
    }

    /// <summary>
    /// Drops a database created by <see cref="CreateDatabaseAsync"/>, terminating all open connections
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task DropDatabaseAsync(string connectionString)
    {
        var databaseName = new NpgsqlConnectionStringBuilder(connectionString).Database;

        await using (var dataSource = NpgsqlDataSource.Create(_container.GetConnectionString()))
        {
            await using (var command = dataSource.CreateCommand($"DROP DATABASE {databaseName} WITH (FORCE)"))
            {
                await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }
        }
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