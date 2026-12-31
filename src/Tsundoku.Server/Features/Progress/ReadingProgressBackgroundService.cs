using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Server.Features.AniList;

namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Synchronizes the reading progress of all linked users at startup and then every hour
/// </summary>
public sealed class ReadingProgressBackgroundService : BackgroundService
{
    #region Fields

    /// <summary>
    /// Time between two runs
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    /// <summary>
    /// Creates the scope of every user
    /// </summary>
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>
    /// Provides the current time and measures the interval
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Logger of the service
    /// </summary>
    private readonly ILogger<ReadingProgressBackgroundService> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressBackgroundService"/> class
    /// </summary>
    /// <param name="scopeFactory">Creates the scope of every user</param>
    /// <param name="timeProvider">Provides the current time and measures the interval</param>
    /// <param name="logger">Logger of the service</param>
    public ReadingProgressBackgroundService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<ReadingProgressBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Synchronizes all linked users one after another
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Only the cancellation leaves this method as an exception. Any other one would stop the application.
    /// </remarks>
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (var userId in await GetLinkedUsersAsync(cancellationToken))
            {
                if (await SyncUserAsync(userId, cancellationToken) == false)
                {
                    return;
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || cancellationToken.IsCancellationRequested == false)
        {
            _logger.LogError(exception, "The users to synchronize the reading progress for could not be determined.");
        }
    }

    /// <summary>
    /// Gets the users whose link has not expired
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>Identifiers of the users</returns>
    private async Task<IReadOnlyList<Guid>> GetLinkedUsersAsync(CancellationToken cancellationToken)
    {
        await using (var scope = _scopeFactory.CreateAsyncScope())
        {
            var now = _timeProvider.GetUtcNow();

            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .AppUsers
                              .Where(user => user.AniListTokenEncrypted != null && user.AniListTokenExpiresAt > now)
                              .OrderBy(user => user.Id)
                              .Select(user => user.Id)
                              .ToListAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Synchronizes a user and logs a failure
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="false"/> if AniList limits the rate, which applies to the remaining users as well</returns>
    private async Task<bool> SyncUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            await using (var scope = _scopeFactory.CreateAsyncScope())
            {
                await scope.ServiceProvider
                           .GetRequiredService<ReadingProgressSyncService>()
                           .SyncAsync(userId, cancellationToken);
            }
        }
        catch (AniListException exception) when (exception.RetryAfter != null)
        {
            _logger.LogWarning("The synchronization of the reading progress ends at the user {UserId}, because AniList limits the rate. It is repeated with the next run.", userId);

            return false;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || cancellationToken.IsCancellationRequested == false)
        {
            _logger.LogError(exception, "The reading progress of the user {UserId} could not be synchronized.", userId);
        }

        return true;
    }

    #endregion // Methods

    #region BackgroundService

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using (var timer = new PeriodicTimer(Interval, _timeProvider))
        {
            do
            {
                await RunAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }

    #endregion // BackgroundService
}