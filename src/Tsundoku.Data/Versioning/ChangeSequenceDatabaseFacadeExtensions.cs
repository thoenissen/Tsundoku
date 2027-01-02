using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Tsundoku.Data.Versioning;

/// <summary>
/// Extension methods of <see cref="DatabaseFacade"/> to serialize the writers of synchronized entities and to read the position of the change sequence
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

    /// <summary>
    /// Reads which database the changes belong to and how far the change sequence has counted
    /// </summary>
    /// <param name="database">Database of the context</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The position</returns>
    /// <remarks>
    /// The identifier consists of the one of the database cluster and the OID of the database. The OID differs after a restore into a
    /// database created in the same cluster, and the identifier of the cluster after a restore into a new one, in which the OID could be the
    /// same. It is not stored in a table, because a backup would contain it.
    /// </remarks>
    public static Task<ChangeHistoryPosition> GetChangeHistoryPositionAsync(this DatabaseFacade database, CancellationToken cancellationToken = default)
    {
        return database.SqlQuery<ChangeHistoryPosition>($"""
                                                         SELECT (SELECT system_identifier FROM pg_control_system())::text
                                                                || '-'
                                                                || (SELECT oid FROM pg_database WHERE datname = current_database())::text AS database_id,
                                                                last_value AS last_sequence
                                                         FROM change_sequence
                                                         """)
                       .SingleAsync(cancellationToken);
    }

    #endregion // Methods
}