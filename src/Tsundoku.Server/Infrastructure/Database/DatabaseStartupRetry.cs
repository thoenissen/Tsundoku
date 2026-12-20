using System.Net.Sockets;

using Npgsql;

namespace Tsundoku.Server.Infrastructure.Database;

/// <summary>
/// Retries database operations on startup while the database is not reachable yet
/// </summary>
/// <remarks>
/// The database container may still be starting when the application starts. Transient connection errors are retried with
/// exponential backoff for a bounded time; every other error fails immediately. Only the error message is logged, never the
/// connection string.
/// </remarks>
public sealed class DatabaseStartupRetry
{
    #region Fields

    /// <summary>
    /// Options of the retries
    /// </summary>
    private readonly DatabaseStartupRetryOptions _options;

    /// <summary>
    /// Provides the elapsed time and the delays
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Logger of the retries
    /// </summary>
    private readonly ILogger<DatabaseStartupRetry> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseStartupRetry"/> class
    /// </summary>
    /// <param name="options">Options of the retries</param>
    /// <param name="timeProvider">Provides the elapsed time and the delays</param>
    /// <param name="logger">Logger of the retries</param>
    public DatabaseStartupRetry(DatabaseStartupRetryOptions options, TimeProvider timeProvider, ILogger<DatabaseStartupRetry> logger)
    {
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Executes an operation and retries it as long as it fails with a transient connection error
    /// </summary>
    /// <param name="operationName">Name of the operation used in the log</param>
    /// <param name="operation">Operation to execute</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ExecuteAsync(string operationName, Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
    {
        var startedAt = _timeProvider.GetTimestamp();
        var delay = _options.InitialDelay;
        var attempt = 0;

        while (true)
        {
            attempt++;

            try
            {
                await operation(cancellationToken);

                return;
            }
            catch (Exception exception) when (FindTransientException(exception) is { } transientException)
            {
                if (_timeProvider.GetElapsedTime(startedAt) + delay > _options.MaxDuration)
                {
                    _logger.LogError("The database is still not reachable after {Attempts} attempts ({Operation}): {Error}", attempt, operationName, transientException.Message);

                    throw;
                }

                _logger.LogWarning("The database is not reachable yet ({Operation}, attempt {Attempt}): {Error} Retrying in {Delay}.", operationName, attempt, transientException.Message, delay);
            }

            await Task.Delay(delay, _timeProvider, cancellationToken);

            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, _options.MaxDelay.Ticks));
        }
    }

    /// <summary>
    /// Finds the transient connection error in an exception or its inner exceptions
    /// </summary>
    /// <param name="exception">Exception thrown by the operation</param>
    /// <returns>The transient exception, or <see langword="null"/> if the error is not transient</returns>
    /// <remarks>
    /// Entity Framework Core may wrap the error of the provider, so the inner exceptions are checked as well.
    /// </remarks>
    private static Exception? FindTransientException(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current is NpgsqlException { IsTransient: true } or SocketException)
            {
                return current;
            }
        }

        return null;
    }

    #endregion // Methods
}