using Npgsql;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// Changes a user like a request that does not take the lock of the change sequence first, which leads to a deadlock with a transaction that holds the lock
/// </summary>
public sealed class CompetingUserUpdate
{
    #region Fields

    /// <summary>
    /// Connection string of the database
    /// </summary>
    private readonly string _connectionString;

    /// <summary>
    /// Identifier of the user
    /// </summary>
    private readonly Guid _userId;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CompetingUserUpdate"/> class
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <param name="userId">Identifier of the user</param>
    public CompetingUserUpdate(string connectionString, Guid userId)
    {
        _connectionString = connectionString;
        _userId = userId;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Ends when the change is committed
    /// </summary>
    public Task Completion { get; private set; } = Task.CompletedTask;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Starts to set the culture of the user to <c>de</c> and returns as soon as the change has locked the row and waits for the change sequence
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The change checks for a deadlock later than the other transaction, so the database aborts the other one.
    /// </remarks>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        Completion = UpdateAsync(cancellationToken);

        await using (var dataSource = NpgsqlDataSource.Create(_connectionString))
        {
            await using (var command = dataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND NOT granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database()))"))
            {
                while (await command.ExecuteScalarAsync(cancellationToken) is not true)
                {
                    Assert.False(Completion.IsCompleted);

                    await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
                }
            }
        }
    }

    /// <summary>
    /// Changes the user
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UpdateAsync(CancellationToken cancellationToken)
    {
        await using (var dataSource = NpgsqlDataSource.Create(_connectionString))
        {
            await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
            {
                await using (var setting = new NpgsqlCommand("SET deadlock_timeout = '60s'", connection))
                {
                    await setting.ExecuteNonQueryAsync(cancellationToken);
                }

                await using (var update = new NpgsqlCommand("UPDATE app_users SET culture = 'de', version = version + 1 WHERE id = $1", connection))
                {
                    update.Parameters.Add(new NpgsqlParameter
                                          {
                                              Value = _userId
                                          });

                    await update.ExecuteNonQueryAsync(cancellationToken);
                }
            }
        }
    }

    #endregion // Methods
}