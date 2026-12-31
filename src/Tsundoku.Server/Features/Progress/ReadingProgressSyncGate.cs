namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Lets only one synchronization of the reading progress run at a time
/// </summary>
/// <remarks>
/// Two simultaneous synchronizations of a user could otherwise store an older list over a newer one. Different users wait for each other as well, because they share the rate limit of AniList anyway.
/// </remarks>
public sealed class ReadingProgressSyncGate : IDisposable
{
    #region Fields

    /// <summary>
    /// Semaphore held by the running synchronization
    /// </summary>
    private readonly SemaphoreSlim _semaphore = new(1);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Runs an operation as soon as no other one is running
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="operation">Operation</param>
    /// <param name="cancellationToken">Token to stop waiting</param>
    /// <returns>The result of the operation</returns>
    public async Task<TResult> RunAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);

        try
        {
            return await operation();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _semaphore.Dispose();
    }

    #endregion // IDisposable
}