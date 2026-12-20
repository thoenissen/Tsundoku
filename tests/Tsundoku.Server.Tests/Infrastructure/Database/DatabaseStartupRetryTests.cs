using System.Net.Sockets;

using Microsoft.Extensions.Logging;

using Npgsql;

using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Tests.Infrastructure.Logging;

namespace Tsundoku.Server.Tests.Infrastructure.Database;

/// <summary>
/// Tests that <see cref="DatabaseStartupRetry"/> waits for the database on startup
/// </summary>
public sealed class DatabaseStartupRetryTests
{
    #region Fields

    /// <summary>
    /// Records the log entries of the retries
    /// </summary>
    private readonly CapturingLoggerProvider _logs = new();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Transient connection errors are retried until the operation succeeds
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TransientErrorsAreRetried()
    {
        var attempts = 0;

        await CreateRetry(TimeSpan.FromSeconds(30)).ExecuteAsync("test",
                                                                 _ =>
                                                                 {
                                                                     attempts++;

                                                                     if (attempts < 3)
                                                                     {
                                                                         throw CreateTransientException();
                                                                     }

                                                                     return Task.CompletedTask;
                                                                 },
                                                                 TestContext.Current.CancellationToken);

        Assert.Equal(3, attempts);
        Assert.Equal(2, _logs.Entries.Count(entry => entry.Level == LogLevel.Warning));
        Assert.DoesNotContain(_logs.Entries, entry => entry.Level == LogLevel.Error);
    }

    /// <summary>
    /// A transient error wrapped by another exception, as Entity Framework Core does, is retried as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WrappedTransientErrorIsRetried()
    {
        var attempts = 0;

        await CreateRetry(TimeSpan.FromSeconds(30)).ExecuteAsync("test",
                                                                 _ =>
                                                                 {
                                                                     attempts++;

                                                                     if (attempts == 1)
                                                                     {
                                                                         throw new InvalidOperationException("Transient failure", CreateTransientException());
                                                                     }

                                                                     return Task.CompletedTask;
                                                                 },
                                                                 TestContext.Current.CancellationToken);

        Assert.Equal(2, attempts);
    }

    /// <summary>
    /// Errors that are not transient fail immediately
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherErrorsAreNotRetried()
    {
        var attempts = 0;
        var retry = CreateRetry(TimeSpan.FromSeconds(30));

        Task Operation(CancellationToken cancellationToken)
        {
            attempts++;

            throw new InvalidOperationException("Not transient");
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => retry.ExecuteAsync("test", Operation, TestContext.Current.CancellationToken));

        Assert.Equal(1, attempts);
        Assert.Empty(_logs.Entries);
    }

    /// <summary>
    /// The retries end with the last error once the maximum duration is exceeded
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RetriesEndAfterMaximumDuration()
    {
        var attempts = 0;
        var retry = CreateRetry(TimeSpan.FromMilliseconds(200));

        Task Operation(CancellationToken cancellationToken)
        {
            attempts++;

            throw CreateTransientException();
        }

        await Assert.ThrowsAsync<NpgsqlException>(() => retry.ExecuteAsync("test", Operation, TestContext.Current.CancellationToken));

        Assert.True(attempts > 1);
        Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Error);
    }

    /// <summary>
    /// Creates a transient connection error
    /// </summary>
    /// <returns>The exception</returns>
    private static NpgsqlException CreateTransientException()
    {
        return new NpgsqlException("Failed to connect", new SocketException((int)SocketError.ConnectionRefused));
    }

    /// <summary>
    /// Creates the retry under test with short delays
    /// </summary>
    /// <param name="maxDuration">Maximum time to wait for the database</param>
    /// <returns>The retry</returns>
    private DatabaseStartupRetry CreateRetry(TimeSpan maxDuration)
    {
        var options = new DatabaseStartupRetryOptions
                      {
                          MaxDuration = maxDuration,
                          InitialDelay = TimeSpan.FromMilliseconds(5),
                          MaxDelay = TimeSpan.FromMilliseconds(20)
                      };

        var loggerFactory = new LoggerFactory([_logs]);

        return new DatabaseStartupRetry(options, TimeProvider.System, loggerFactory.CreateLogger<DatabaseStartupRetry>());
    }

    #endregion // Methods
}