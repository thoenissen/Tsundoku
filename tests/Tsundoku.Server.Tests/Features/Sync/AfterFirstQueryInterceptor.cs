using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Runs an action right after the first query of a context, which simulates a change committed between two queries
/// </summary>
public sealed class AfterFirstQueryInterceptor : DbCommandInterceptor
{
    #region Fields

    /// <summary>
    /// Action to run after the first query
    /// </summary>
    private readonly Func<CancellationToken, Task> _action;

    /// <summary>
    /// Whether the action has already run
    /// </summary>
    private bool _hasRun;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AfterFirstQueryInterceptor"/> class
    /// </summary>
    /// <param name="action">Action to run after the first query</param>
    public AfterFirstQueryInterceptor(Func<CancellationToken, Task> action)
    {
        _action = action;
    }

    #endregion // Constructor

    #region DbCommandInterceptor

    /// <inheritdoc/>
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (_hasRun == false)
        {
            _hasRun = true;

            await _action(cancellationToken);
        }

        return result;
    }

    #endregion // DbCommandInterceptor
}