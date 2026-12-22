using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Tsundoku.Data.Versioning;

/// <summary>
/// Extension methods of <see cref="DatabaseFacade"/> to serialize the writers of synchronized entities
/// </summary>
public static class ChangeSequenceDatabaseFacadeExtensions
{
    #region Methods

    /// <summary>
    /// Takes the advisory lock of the <see cref="ChangeSequenceTrigger"/> until the current transaction ends
    /// </summary>
    /// <param name="database">Database of the context</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The trigger takes the lock only at the first write. A transaction that takes it before its first read decides
    /// on values no other writer can change before the transaction ends.
    /// </remarks>
    public static async Task AcquireChangeSequenceLockAsync(this DatabaseFacade database, CancellationToken cancellationToken = default)
    {
        if (database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("The lock of the change sequence is bound to a transaction, but no transaction is active.");
        }

        await database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ChangeSequenceTrigger.LockKey})", cancellationToken);
    }

    #endregion // Methods
}