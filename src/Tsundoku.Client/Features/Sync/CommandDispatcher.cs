using Tsundoku.Client.Features.Covers;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Changes the collection, which is the only way pages write
/// </summary>
/// <remarks>
/// A change is visible in the <see cref="CollectionStore"/> at once and undone if the server rejects it. Until the server answers, it is
/// kept on the device and sent again automatically.
/// </remarks>
public sealed class CommandDispatcher
{
    #region Fields

    /// <summary>
    /// Store showing the changes
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Stores the commands on the device and sends them to the server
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
    /// <param name="syncService">Stores the commands on the device and sends them to the server</param>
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
    /// Applies commands to the store, stores them on the device and sends them to the server
    /// </summary>
    /// <param name="commands">Commands in the order in which they are executed</param>
    /// <param name="cover">Image that has to be uploaded before the only command is sent, or <see langword="null"/> if there is none</param>
    /// <param name="showResults">
    /// Called with the results if the first attempt was answered. It returns whether the user has been shown a refusal; otherwise, and for every
    /// later attempt, the refusal is added to <see cref="CollectionStore.Refusals"/>.
    /// </param>
    /// <returns>The commands after the first attempt. Unanswered ones are sent again without any action of the caller.</returns>
    /// <remarks>
    /// A pull follows every answer. It replaces the applied commands by their effect and shows what the server stores instead of a rejected change.
    /// </remarks>
    public async Task<CommandSubmission> DispatchAsync(IReadOnlyList<SyncCommand> commands, CoverUpload? cover = null, Func<IReadOnlyList<SyncCommandResult>, bool>? showResults = null)
    {
        if (commands.Count == 0)
        {
            return new CommandSubmission
                   {
                       Results = [],
                       Completion = Task.FromResult<IReadOnlyList<SyncCommandResult>>([])
                   };
        }

        var now = _timeProvider.GetUtcNow();
        var pending = _store.AddPending(commands.Select(command => AddTime(command, now)).ToList(), now, cover, out var droppedCovers);

        await _syncService.SubmitAsync(pending, droppedCovers);

        // From here on, a later attempt reports a refusal itself.
        foreach (var entry in pending)
        {
            entry.IsAwaited = false;
        }

        var results = pending.All(entry => entry.Completion.IsCompleted)
                          ? pending.Select(entry => entry.Result)
                                   .OfType<SyncCommandResult>()
                                   .ToList()
                          : null;
        var isShown = results != null && showResults?.Invoke(results) == true;
        var refusals = pending.Select(entry => entry.Refusal)
                              .OfType<OutboxRefusal>()
                              .ToList();

        if (isShown)
        {
            await _syncService.DismissRefusalsAsync(refusals);
        }
        else
        {
            _store.AddRefusals(refusals);
        }

        return new CommandSubmission
               {
                   Results = results,
                   Completion = GetCompletionAsync(pending)
               };
    }

    /// <summary>
    /// Reports a change that could not even be sent, for example because the file of a cover cannot be read and the page that would tell it
    /// is no longer shown
    /// </summary>
    /// <param name="command">Command that was not sent</param>
    /// <param name="reason">Reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task ReportRefusalAsync(SyncCommand command, OutboxRefusalReason reason)
    {
        return _syncService.ReportRefusalAsync(new OutboxRefusal
                                               {
                                                   CommandId = command.CommandId,
                                                   Command = command,
                                                   Reason = reason
                                               },
                                               _timeProvider.GetUtcNow());
    }

    /// <summary>
    /// Removes refusals the user has seen
    /// </summary>
    /// <param name="refusals">Refusals</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task DismissRefusalsAsync(IReadOnlyList<OutboxRefusal> refusals)
    {
        return _syncService.DismissRefusalsAsync(refusals);
    }

    /// <summary>
    /// Adds the time of the action to a receipt, because the command can reach the server much later
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="now">Current point in time</param>
    /// <returns>The command; a receipt that already carries a time keeps it</returns>
    private static SyncCommand AddTime(SyncCommand command, DateTimeOffset now)
    {
        return command switch
               {
                   SetVolumeStatusCommand { Status: VolumeStatus.Received, ReceivedAt: null } status => status with
                                                                                                               {
                                                                                                                   ReceivedAt = now
                                                                                                               },
                   MarkVolumeReceivedCommand { ReceivedAt: null } received => received with
                                                                                       {
                                                                                           ReceivedAt = now
                                                                                       },
                   _ => command
               };
    }

    /// <summary>
    /// Waits until all commands are answered
    /// </summary>
    /// <param name="pending">Commands</param>
    /// <returns>One result per command, in the order of the commands</returns>
    private static async Task<IReadOnlyList<SyncCommandResult>> GetCompletionAsync(IReadOnlyList<PendingCommand> pending)
    {
        return await Task.WhenAll(pending.Select(entry => entry.Completion));
    }

    #endregion // Methods
}