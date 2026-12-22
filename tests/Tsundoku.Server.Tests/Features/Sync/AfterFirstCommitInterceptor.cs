using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Runs an action right after the first transaction of a context is committed, which simulates a change committed between two transactions
/// </summary>
public sealed class AfterFirstCommitInterceptor : DbTransactionInterceptor
{
    #region Fields

    /// <summary>
    /// Action to run after the first commit
    /// </summary>
    private readonly Func<CancellationToken, Task> _action;

    /// <summary>
    /// Whether the action has already run
    /// </summary>
    private bool _hasRun;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AfterFirstCommitInterceptor"/> class
    /// </summary>
    /// <param name="action">Action to run after the first commit</param>
    public AfterFirstCommitInterceptor(Func<CancellationToken, Task> action)
    {
        _action = action;
    }

    #endregion // Constructor

    #region DbTransactionInterceptor

    /// <inheritdoc/>
    public override async Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (_hasRun == false)
        {
            _hasRun = true;

            await _action(cancellationToken);
        }
    }

    #endregion // DbTransactionInterceptor
}