using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Exchanges changes between the <see cref="CollectionStore"/> and the server
/// </summary>
/// <remarks>
/// Requests are sent strictly one after another in the order of the calls. Commands therefore reach the server in the order
/// they were dispatched, and a pull contains the effect of every command acknowledged before it.
/// </remarks>
public sealed class SyncService
{
    #region Fields

    /// <summary>
    /// Client of the synchronization API
    /// </summary>
    private readonly SyncClient _client;

    /// <summary>
    /// Store receiving the changes
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Completes when the last call has finished
    /// </summary>
    private Task _lastCall = Task.CompletedTask;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncService"/> class
    /// </summary>
    /// <param name="client">Client of the synchronization API</param>
    /// <param name="store">Store receiving the changes</param>
    public SyncService(SyncClient client, CollectionStore store)
    {
        _client = client;
        _store = store;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Loads the changes since the last pull into the store
    /// </summary>
    /// <returns><see langword="true"/> if the changes were loaded</returns>
    public Task<bool> PullAsync()
    {
        return PullAsync([]);
    }

    /// <summary>
    /// Loads the changes since the last pull into the store and gives up on commands the server did not answer
    /// </summary>
    /// <param name="abandoned">Pending commands to remove, regardless of whether the changes can be loaded</param>
    /// <returns><see langword="true"/> if the changes were loaded</returns>
    /// <remarks>
    /// The server may have applied the commands, although it did not answer. The changes and the removal then reach the pages in one step.
    /// A failure is reported to the store, which tells the pages if the collection has never been loaded.
    /// </remarks>
    public Task<bool> PullAsync(IReadOnlyCollection<PendingCommand> abandoned)
    {
        return RunInOrderAsync(async () =>
                               {
                                   var changes = await _client.GetChangesAsync(_store.Cursor);

                                   if (changes == null)
                                   {
                                       _store.Discard(abandoned);
                                       _store.ReportLoadFailure();

                                       return false;
                                   }

                                   _store.ApplyChanges(changes, abandoned);

                                   return true;
                               });
    }

    /// <summary>
    /// Sends pending commands and processes their results in the store
    /// </summary>
    /// <param name="pending">Pending commands</param>
    /// <returns>The results in the order of the commands, or <see langword="null"/> if the server did not return them</returns>
    public Task<IReadOnlyList<SyncCommandResult>?> SendAsync(IReadOnlyList<PendingCommand> pending)
    {
        return RunInOrderAsync(async () =>
                               {
                                   var commands = pending.Select(entry => entry.Command)
                                                         .ToList();
                                   var results = await _client.SendAsync(commands);

                                   if (results != null)
                                   {
                                       _store.Complete(pending, results);
                                   }

                                   return results;
                               });
    }

    /// <summary>
    /// Runs a call after all earlier calls have finished
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="call">Call</param>
    /// <returns>The result of the call</returns>
    private async Task<TResult> RunInOrderAsync<TResult>(Func<Task<TResult>> call)
    {
        var previousCall = _lastCall;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _lastCall = completion.Task;

        await previousCall;

        try
        {
            return await call();
        }
        finally
        {
            completion.SetResult();
        }
    }

    #endregion // Methods
}