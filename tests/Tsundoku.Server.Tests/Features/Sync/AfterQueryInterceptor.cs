using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Runs an action once, right after the first query of a table, which simulates a change committed between two queries
/// </summary>
public sealed class AfterQueryInterceptor : DbCommandInterceptor
{
    #region Fields

    /// <summary>
    /// Part of the SQL that identifies a query of the table
    /// </summary>
    private readonly string _tableClause;

    /// <summary>
    /// Action to run after the query
    /// </summary>
    private readonly Func<CancellationToken, Task> _action;

    /// <summary>
    /// Whether the action has already run
    /// </summary>
    private bool _hasRun;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AfterQueryInterceptor"/> class
    /// </summary>
    /// <param name="table">Name of the table</param>
    /// <param name="action">Action to run after the query</param>
    public AfterQueryInterceptor(string table, Func<CancellationToken, Task> action)
    {
        _tableClause = $"FROM {table} ";
        _action = action;
    }

    #endregion // Constructor

    #region DbCommandInterceptor

    /// <inheritdoc/>
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (_hasRun == false
            && command.CommandText.Contains(_tableClause, StringComparison.Ordinal))
        {
            _hasRun = true;

            await _action(cancellationToken);
        }

        return result;
    }

    #endregion // DbCommandInterceptor
}