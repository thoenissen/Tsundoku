using Npgsql;

namespace Tsundoku.Data.Versioning;

/// <summary>
/// Extension methods of <see cref="TsundokuDbContext"/> to change synchronized entities based on their current state
/// </summary>
public static class ChangeSequenceDbContextExtensions
{
    #region Constants

    /// <summary>
    /// Maximum number of attempts if the database reports a deadlock
    /// </summary>
    private const int MaxAttempts = 3;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Runs an operation in a transaction that holds the lock of the change sequence from the start
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="context">Context without unsaved changes; everything it tracks is discarded</param>
    /// <param name="operation">Reads the current state, changes it and saves it; it can run several times</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The result of the operation</returns>
    /// <remarks>
    /// Code that saves without taking the lock first locks the row before the trigger waits for the lock. If it changes the same row at the same time,
    /// both wait for each other until the database aborts one of them. If this transaction is aborted, the operation is repeated and finds the change of the other one.
    /// </remarks>
    public static async Task<TResult> ExecuteWithChangeSequenceLockAsync<TResult>(this TsundokuDbContext context, Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        var attempt = 1;

        while (true)
        {
            context.ChangeTracker.Clear();

            try
            {
                await using (var transaction = await context.Database.BeginTransactionAsync(cancellationToken))
                {
                    await context.Database.AcquireChangeSequenceLockAsync(cancellationToken);

                    var result = await operation(cancellationToken);

                    await transaction.CommitAsync(cancellationToken);

                    return result;
                }
            }
            catch (Exception exception) when (attempt < MaxAttempts && IsDeadlock(exception))
            {
                attempt++;
            }
        }
    }

    /// <summary>
    /// Checks whether an operation failed because the database aborted it to resolve a deadlock
    /// </summary>
    /// <param name="exception">Exception thrown by the operation</param>
    /// <returns><see langword="true"/> if the exception was caused by a deadlock</returns>
    private static bool IsDeadlock(Exception exception)
    {
        return exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected };
    }

    #endregion // Methods
}