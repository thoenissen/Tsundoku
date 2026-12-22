using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Changes the collection, which is the only way pages write
/// </summary>
/// <remarks>
/// A change is visible in the <see cref="CollectionStore"/> at once and undone if the server rejects it or does not answer.
/// </remarks>
public sealed class CommandDispatcher
{
    #region Fields

    /// <summary>
    /// Store showing the changes
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Sends the commands to the server
    /// </summary>
    private readonly SyncService _syncService;

    /// <summary>
    /// Provides the point in time of a dispatch
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandDispatcher"/> class
    /// </summary>
    /// <param name="store">Store showing the changes</param>
    /// <param name="syncService">Sends the commands to the server</param>
    /// <param name="timeProvider">Provides the point in time of a dispatch</param>
    public CommandDispatcher(CollectionStore store, SyncService syncService, TimeProvider timeProvider)
    {
        _store = store;
        _syncService = syncService;
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Applies commands to the store and sends them to the server in one request
    /// </summary>
    /// <param name="commands">Commands in the order in which they are executed</param>
    /// <returns>
    /// One result per command, in the order of the commands, or <see langword="null"/> if the server did not answer. In this case it may
    /// still have applied commands, and dispatching the same instances again does not apply them twice.
    /// </returns>
    /// <remarks>
    /// A pull follows in every case. It replaces the applied commands by their effect and shows what the server stores instead of a rejected
    /// or unanswered change.
    /// </remarks>
    public async Task<IReadOnlyList<SyncCommandResult>?> DispatchAsync(IReadOnlyList<SyncCommand> commands)
    {
        if (commands.Count == 0)
        {
            return [];
        }

        var pending = _store.AddPending(commands, _timeProvider.GetUtcNow());
        var results = await _syncService.SendAsync(pending);

        await _syncService.PullAsync(results == null
                                         ? pending
                                         : []);

        return results;
    }

    #endregion // Methods
}