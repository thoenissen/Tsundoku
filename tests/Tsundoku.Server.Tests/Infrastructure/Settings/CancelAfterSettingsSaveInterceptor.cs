using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Tsundoku.Data.Entities;

namespace Tsundoku.Server.Tests.Infrastructure.Settings;

/// <summary>
/// Cancels a token as soon as changes of system settings have been saved
/// </summary>
/// <remarks>
/// This simulates a request that is cancelled right after the database has stored the settings.
/// </remarks>
public sealed class CancelAfterSettingsSaveInterceptor : SaveChangesInterceptor, IDisposable
{
    #region Fields

    /// <summary>
    /// Source of the token cancelled after the save
    /// </summary>
    private readonly CancellationTokenSource _cancellationTokenSource = new();

    /// <summary>
    /// Context currently saving changes of system settings
    /// </summary>
    private DbContext? _savingContext;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Token cancelled after changes of system settings have been saved
    /// </summary>
    public CancellationToken CancellationToken => _cancellationTokenSource.Token;

    #endregion // Properties

    #region SaveChangesInterceptor

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context
            && context.ChangeTracker.Entries<SystemSetting>().Any(entry => entry.State != EntityState.Unchanged))
        {
            _savingContext = context;
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <inheritdoc/>
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context != null
            && ReferenceEquals(eventData.Context, _savingContext))
        {
            await _cancellationTokenSource.CancelAsync();
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    #endregion // SaveChangesInterceptor

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _cancellationTokenSource.Dispose();
    }

    #endregion // IDisposable
}