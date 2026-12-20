using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tsundoku.Server.Tests.Features.Account;

/// <summary>
/// Runs an action right before the first save of a context, which simulates a change made by a simultaneous request
/// </summary>
public sealed class BeforeFirstSaveInterceptor : SaveChangesInterceptor
{
    #region Fields

    /// <summary>
    /// Action to run before the first save
    /// </summary>
    private readonly Func<CancellationToken, Task> _action;

    /// <summary>
    /// Whether the action has already run
    /// </summary>
    private bool _hasRun;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="BeforeFirstSaveInterceptor"/> class
    /// </summary>
    /// <param name="action">Action to run before the first save</param>
    public BeforeFirstSaveInterceptor(Func<CancellationToken, Task> action)
    {
        _action = action;
    }

    #endregion // Constructor

    #region SaveChangesInterceptor

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (_hasRun == false)
        {
            _hasRun = true;

            await _action(cancellationToken);
        }

        return result;
    }

    #endregion // SaveChangesInterceptor
}