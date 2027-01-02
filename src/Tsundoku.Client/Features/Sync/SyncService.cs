using System.Text.Json;

using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Exchanges changes between the <see cref="CollectionStore"/> and the server and keeps the collection and the unanswered changes in the
/// <see cref="LocalStore"/>
/// </summary>
/// <remarks>
/// <para>
/// Requests are sent strictly one after another in the order of the calls. Commands therefore reach the server in the order
/// they were dispatched, and a pull contains the effect of every command acknowledged before it.
/// Everything stored on the device is loaded before the first request.
/// </para>
/// <para>
/// Nothing is given up without an answer: commands and the pull after them are repeated with a growing delay. Only the images of covers are
/// uploaded beside this order, because an upload changes no entity. A command never waits for the image of another one.
/// </para>
/// </remarks>
public sealed class SyncService : IDisposable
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
    /// Data stored on the device
    /// </summary>
    private readonly LocalStore _localStore;

    /// <summary>
    /// Uploads the images of covers
    /// </summary>
    private readonly CoverClient _coverClient;

    /// <summary>
    /// Tells when the connection is lost or returns
    /// </summary>
    private readonly ConnectivityService _connectivity;

    /// <summary>
    /// Repeats sending and the pull after it
    /// </summary>
    private readonly RetryTimer _sendRetry;

    /// <summary>
    /// Repeats the uploads
    /// </summary>
    private readonly RetryTimer _uploadRetry;

    /// <summary>
    /// Commands answered since the last end of a pull, whose results are passed on after the next one
    /// </summary>
    private readonly List<PendingCommand> _answered = [];

    /// <summary>
    /// Whether the data stored on the device was requested
    /// </summary>
    private bool _isStoredDataRequested;

    /// <summary>
    /// Whether the server has answered commands since the last successful pull
    /// </summary>
    /// <remarks>
    /// This does not follow from the acknowledged commands: if all commands were rejected, none is left, but the pull has to show why.
    /// </remarks>
    private bool _isPullDue;

    /// <summary>
    /// Whether all waiting images are being uploaded
    /// </summary>
    private bool _isUploadRoundRunning;

    /// <summary>
    /// Completes when the last call has finished
    /// </summary>
    private Task _lastCall = Task.CompletedTask;

    /// <summary>
    /// Completes when the last upload has finished
    /// </summary>
    private Task _lastUpload = Task.CompletedTask;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncService"/> class
    /// </summary>
    /// <param name="client">Client of the synchronization API</param>
    /// <param name="store">Store receiving the changes</param>
    /// <param name="localStore">Data stored on the device</param>
    /// <param name="coverClient">Uploads the images of covers</param>
    /// <param name="connectivity">Tells when the connection is lost or returns</param>
    /// <param name="timeProvider">Measures the delay of the repetitions</param>
    public SyncService(SyncClient client, CollectionStore store, LocalStore localStore, CoverClient coverClient, ConnectivityService connectivity, TimeProvider timeProvider)
    {
        _client = client;
        _store = store;
        _localStore = localStore;
        _coverClient = coverClient;
        _connectivity = connectivity;
        _sendRetry = new RetryTimer(timeProvider, () => _ = SendAsync(null));
        _uploadRetry = new RetryTimer(timeProvider, () => _ = UploadWaitingCoversAsync());

        _connectivity.Changed += OnConnectivityChanged;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Sends the waiting commands and then loads the changes since the last pull into the store, also if the commands were not answered
    /// </summary>
    /// <returns><see langword="true"/> if the changes were loaded</returns>
    /// <remarks>
    /// A failure is reported to the store, which tells the pages if the collection is not stored on the device either.
    /// </remarks>
    public Task<bool> PullAsync()
    {
        return RunInOrderAsync(async () =>
                               {
                                   var isAnswered = await SendWaitingCommandsAsync();
                                   var isPulled = await PullChangesAsync();

                                   FinishCall(isAnswered && _isPullDue == false);

                                   return isPulled;
                               });
    }

    /// <summary>
    /// Stores new commands on the device and makes the first attempt to send them, if necessary after uploading their image
    /// </summary>
    /// <param name="pending">New commands, which are already pending in the store</param>
    /// <param name="droppedCovers">Identifiers of the commands the new ones have removed from the store</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// A command that cannot be stored is sent all the same.
    /// </remarks>
    public async Task SubmitAsync(IReadOnlyList<PendingCommand> pending, IReadOnlyList<Guid> droppedCovers)
    {
        var isStored = await _localStore.SaveCommandsAsync(pending, droppedCovers);

        _store.MarkSaved(pending, isStored);

        if (pending.FirstOrDefault(entry => entry.Cover != null) is { } cover
            && await UploadCoverAsync(cover) == false)
        {
            return;
        }

        await SendAsync(pending);
    }

    /// <summary>
    /// Reports a change that could not even be sent
    /// </summary>
    /// <param name="refusal">Refusal</param>
    /// <param name="refusedAt">Point in time of the refusal</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ReportRefusalAsync(OutboxRefusal refusal, DateTimeOffset refusedAt)
    {
        _store.AddRefusals([refusal]);

        await _localStore.SaveRefusalAsync(refusal, refusedAt);
    }

    /// <summary>
    /// Removes refusals the user knows about from the store and from the device
    /// </summary>
    /// <param name="refusals">Refusals</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task DismissRefusalsAsync(IReadOnlyList<OutboxRefusal> refusals)
    {
        if (refusals.Count > 0)
        {
            _store.RemoveRefusals(refusals);

            await _localStore.RemoveCommandsAsync(refusals.Select(refusal => refusal.CommandId).ToList());
        }
    }

    /// <summary>
    /// Gets the reason the user is told
    /// </summary>
    /// <param name="error">Reason of the server</param>
    /// <returns>The reason</returns>
    private static OutboxRefusalReason GetReason(SyncCommandError? error)
    {
        return error switch
               {
                   SyncCommandError.Deleted => OutboxRefusalReason.Deleted,
                   SyncCommandError.DuplicateIsbn => OutboxRefusalReason.DuplicateIsbn,
                   _ => OutboxRefusalReason.NotSaved
               };
    }

    /// <summary>
    /// Creates the refusal of a command
    /// </summary>
    /// <param name="pending">Command</param>
    /// <param name="reason">Reason</param>
    /// <returns>The refusal</returns>
    private static OutboxRefusal CreateRefusal(PendingCommand pending, OutboxRefusalReason reason)
    {
        return new OutboxRefusal
               {
                   CommandId = pending.Command.CommandId,
                   Command = pending.Command,
                   Reason = reason
               };
    }

    /// <summary>
    /// Creates the result of a command the client gives up itself
    /// </summary>
    /// <param name="pending">Command</param>
    /// <param name="error">Reason the server would give</param>
    /// <returns>The result</returns>
    private static SyncCommandResult CreateRejection(PendingCommand pending, SyncCommandError error)
    {
        return new SyncCommandResult
               {
                   CommandId = pending.Command.CommandId,
                   Status = SyncCommandStatus.Rejected,
                   Error = error
               };
    }

    /// <summary>
    /// Reads a stored command
    /// </summary>
    /// <param name="stored">Stored command</param>
    /// <returns>The command, or <see langword="null"/> if it cannot be read</returns>
    private static SyncCommand? ReadCommand(StoredCommand stored)
    {
        try
        {
            return JsonSerializer.Deserialize<SyncCommand>(stored.Command, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Sends the waiting commands and pulls if this is due
    /// </summary>
    /// <param name="pending">
    /// New commands whose first attempt this is, or <see langword="null"/> to send in any case. Nothing is sent if an earlier request has already
    /// contained all of them: several changes made during a hanging request would otherwise wait for one timeout after another.
    /// </param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task SendAsync(IReadOnlyList<PendingCommand>? pending)
    {
        return RunInOrderAsync(async () =>
                               {
                                   if (pending?.All(entry => entry.IsWaiting || entry.Result != null) == true)
                                   {
                                       return false;
                                   }

                                   var isAnswered = await SendWaitingCommandsAsync();

                                   if (_isPullDue)
                                   {
                                       await PullChangesAsync();
                                   }

                                   FinishCall(isAnswered && _isPullDue == false);

                                   return true;
                               });
    }

    /// <summary>
    /// Sends the unanswered commands, including the ones added in the meantime, until nothing is left or a request is not answered
    /// </summary>
    /// <returns><see langword="true"/> if every request was answered</returns>
    private async Task<bool> SendWaitingCommandsAsync()
    {
        while (_store.GetSendable() is { Count: > 0 } commands)
        {
            var answer = await SendCommandsAsync(commands);

            if (answer.Results == null
                && (answer.IsMalformed == false || await SendOneByOneAsync(commands) == false))
            {
                _store.MarkWaiting(commands.Where(entry => entry.Result == null).ToList());

                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Sends commands one by one after the server could not read the request, to find the one it cannot read
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns><see langword="true"/> if all commands are answered or given up</returns>
    /// <remarks>
    /// Something between the app and the server can refuse every request in the same way, and then nothing may be given up. Only if the server
    /// answers an empty request, the refusal belongs to the command. This is checked for every command that would be given up.
    /// </remarks>
    private async Task<bool> SendOneByOneAsync(IReadOnlyList<PendingCommand> commands)
    {
        foreach (var command in commands)
        {
            // The request with a single command was the one that could not be read.
            var isMalformed = commands.Count == 1;

            if (isMalformed == false)
            {
                var answer = await SendCommandsAsync([command]);

                if (answer.Results != null)
                {
                    continue;
                }

                isMalformed = answer.IsMalformed;
            }

            if (isMalformed == false || (await _client.SendAsync([])).Results == null)
            {
                return false;
            }

            await TakeResultsAsync([command], [CreateRejection(command, SyncCommandError.Invalid)]);
        }

        return true;
    }

    /// <summary>
    /// Sends commands in one request and takes over their results
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>The answer</returns>
    private async Task<SyncCommandsAnswer> SendCommandsAsync(IReadOnlyList<PendingCommand> commands)
    {
        var answer = await _client.SendAsync(commands.Select(entry => entry.Command).ToList());

        if (answer.Results != null)
        {
            _isPullDue = true;
            _sendRetry.Reset();

            await TakeResultsAsync(commands, answer.Results);
        }

        return answer;
    }

    /// <summary>
    /// Takes over results; they are passed on after the next pull
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <param name="results">Results in the order of the commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task TakeResultsAsync(IReadOnlyList<PendingCommand> commands, IReadOnlyList<SyncCommandResult> results)
    {
        _store.Complete(commands, results);
        _answered.AddRange(commands);

        foreach (var command in commands.Where(command => command.Result is { Status: SyncCommandStatus.Rejected }))
        {
            command.Refusal = CreateRefusal(command, GetReason(command.Result?.Error));
        }

        await SaveRefusalsAsync(commands);
    }

    /// <summary>
    /// Marks the refused ones of some commands on the device, so that they are still reported if the app is closed right now
    /// </summary>
    /// <param name="commands">Answered commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SaveRefusalsAsync(IReadOnlyList<PendingCommand> commands)
    {
        var refusals = commands.Select(command => command.Refusal)
                               .OfType<OutboxRefusal>()
                               .ToList();

        if (refusals.Count > 0)
        {
            await _localStore.RefuseCommandsAsync(refusals);
        }
    }

    /// <summary>
    /// Loads the changes since the last pull into the store and saves them on the device
    /// </summary>
    /// <returns><see langword="true"/> if the changes were loaded</returns>
    private async Task<bool> PullChangesAsync()
    {
        var since = _store.Cursor;
        var changes = await _client.GetChangesAsync(since, _store.DatabaseId);

        if (changes == null)
        {
            _store.ReportLoadFailure();

            return false;
        }

        _isPullDue = false;

        var acknowledged = _store.ApplyChanges(changes);

        await _localStore.SaveChangesAsync(changes, since, acknowledged);
        await DropFulfilledRefusalsAsync();

        return true;
    }

    /// <summary>
    /// Removes the refused resolutions of scans that are no longer open, because somebody else has dismissed them
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The server gives the same reason if the volume was deleted. Then the scan is still open, and the user has to know about it.
    /// </remarks>
    private async Task DropFulfilledRefusalsAsync()
    {
        var openScanIds = _store.GetUnresolvedScans().Select(scan => scan.Id).ToHashSet();
        var fulfilled = _store.Refusals
                              .Concat(_answered.Select(entry => entry.Refusal).OfType<OutboxRefusal>())
                              .Where(refusal => refusal is { Reason: OutboxRefusalReason.Deleted, Command: ResolveUnresolvedScanCommand resolve }
                                                && openScanIds.Contains(resolve.EntityId) == false)
                              .ToList();

        foreach (var entry in _answered.Where(entry => entry.Refusal != null && fulfilled.Contains(entry.Refusal)))
        {
            entry.Refusal = null;
        }

        await DismissRefusalsAsync(fulfilled);
    }

    /// <summary>
    /// Passes the results on and schedules the next attempt if something is left to do
    /// </summary>
    /// <param name="isDone">Whether every request was answered</param>
    private void FinishCall(bool isDone)
    {
        if (isDone)
        {
            _sendRetry.Reset();
        }
        else if (_connectivity.IsOnline)
        {
            _sendRetry.Schedule();
        }

        var answered = _answered.ToList();

        _answered.Clear();

        FinishCommands(answered);
    }

    /// <summary>
    /// Passes the results of commands on and reports the refusals nobody is waiting for
    /// </summary>
    /// <param name="commands">Answered commands</param>
    private void FinishCommands(IReadOnlyList<PendingCommand> commands)
    {
        _store.AddRefusals(commands.Where(command => command.IsAwaited == false)
                                   .Select(command => command.Refusal)
                                   .OfType<OutboxRefusal>()
                                   .ToList());

        foreach (var command in commands)
        {
            command.Finish();
        }
    }

    /// <summary>
    /// Uploads the images of all waiting covers and then sends their commands
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Nothing depends on the order of the images, so the next one is tried after a failure: an image that always fails does not hold up the others.
    /// </remarks>
    private async Task UploadWaitingCoversAsync()
    {
        if (_isUploadRoundRunning)
        {
            return;
        }

        _isUploadRoundRunning = true;

        try
        {
            foreach (var cover in _store.GetWaitingCovers())
            {
                if (await UploadCoverAsync(cover))
                {
                    _ = SendAsync(null);
                }
            }
        }
        finally
        {
            _isUploadRoundRunning = false;
        }
    }

    /// <summary>
    /// Uploads the image of a cover after all earlier uploads have finished
    /// </summary>
    /// <param name="pending">Command that assigns the cover</param>
    /// <returns><see langword="true"/> if the image is stored on the server, so the command can be sent</returns>
    private async Task<bool> UploadCoverAsync(PendingCommand pending)
    {
        var previousUpload = _lastUpload;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _lastUpload = completion.Task;

        await previousUpload;

        try
        {
            return await UploadCoverNowAsync(pending);
        }
        finally
        {
            // This also covers the images that failed before, because a successful upload starts again with the shortest delay.
            if (_connectivity.IsOnline && _store.GetWaitingCovers().Any(entry => entry.IsWaiting))
            {
                _uploadRetry.Schedule();
            }

            completion.SetResult();
        }
    }

    /// <summary>
    /// Uploads the image of a cover and takes over the outcome
    /// </summary>
    /// <param name="pending">Command that assigns the cover</param>
    /// <returns><see langword="true"/> if the image is stored on the server, so the command can be sent</returns>
    private async Task<bool> UploadCoverNowAsync(PendingCommand pending)
    {
        // The cover can have been dropped or uploaded by another attempt while this one was waiting.
        if (_store.Contains(pending) == false || pending.Cover is not { } cover)
        {
            return pending.Refusal == null && pending.Cover == null;
        }

        var status = await _coverClient.UploadAsync(cover);

        if (_store.Contains(pending) == false)
        {
            return false;
        }

        switch (status)
        {
            case CoverUploadStatus.Stored:
                {
                    // All of this happens in one step: a later command must neither be sent before this one nor be stored on the device while
                    // this one still has its image, because it would be uploaded and assigned after the later one once the app is restarted.
                    _store.AcceptCover(pending);
                    _ = _localStore.DropCoverImageAsync(pending.Command.CommandId);
                    _uploadRetry.Reset();

                    return true;
                }

            case CoverUploadStatus.TooLarge:
                {
                    await RefuseCoverAsync(pending, OutboxRefusalReason.CoverTooLarge);

                    return false;
                }

            case CoverUploadStatus.Unsupported:
                {
                    await RefuseCoverAsync(pending, OutboxRefusalReason.CoverUnsupported);

                    return false;
                }

            case CoverUploadStatus.Conflict:
                {
                    await RefuseCoverAsync(pending, OutboxRefusalReason.CoverConflict);

                    return false;
                }

            default:
                {
                    _store.MarkWaiting([pending]);

                    return false;
                }
        }
    }

    /// <summary>
    /// Gives up a cover the server will never accept. The command carries nothing else, so no other change is lost.
    /// </summary>
    /// <param name="pending">Command that assigns the cover</param>
    /// <param name="reason">Reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RefuseCoverAsync(PendingCommand pending, OutboxRefusalReason reason)
    {
        pending.Cover = null;
        pending.Refusal = CreateRefusal(pending, reason);

        _store.Complete([pending], [CreateRejection(pending, SyncCommandError.CoverNotFound)]);

        await SaveRefusalsAsync([pending]);

        FinishCommands([pending]);
    }

    /// <summary>
    /// Runs a call after all earlier calls have finished and the data stored on the device is loaded
    /// </summary>
    /// <param name="call">Call</param>
    /// <returns>The result of the call</returns>
    private async Task<bool> RunInOrderAsync(Func<Task<bool>> call)
    {
        var previousCall = _lastCall;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _lastCall = completion.Task;

        await previousCall;

        try
        {
            await LoadStoredDataAsync();

            return await call();
        }
        finally
        {
            completion.SetResult();
        }
    }

    /// <summary>
    /// Loads the collection and the commands stored on the device into the store with the first call
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadStoredDataAsync()
    {
        if (_isStoredDataRequested)
        {
            return;
        }

        _isStoredDataRequested = true;

        var collection = await _localStore.LoadCollectionAsync();
        var commands = await _localStore.LoadOutboxAsync();
        var pending = new List<PendingCommand>();
        var refusals = new List<OutboxRefusal>();

        foreach (var stored in commands)
        {
            var command = ReadCommand(stored);

            if (command == null || stored.Refusal != null)
            {
                refusals.Add(new OutboxRefusal
                             {
                                 CommandId = stored.CommandId,
                                 Command = command,
                                 Reason = Enum.TryParse<OutboxRefusalReason>(stored.Refusal, out var reason)
                                              ? reason
                                              : OutboxRefusalReason.NotSaved
                             });
            }
            else
            {
                pending.Add(new PendingCommand
                            {
                                Command = command,
                                DispatchedAt = stored.DispatchedAt,
                                Cover = stored.Cover,
                                IsSaved = true,
                                IsStored = true,
                                IsWaiting = true
                            });
            }
        }

        _store.Restore(collection, pending, refusals);

        _ = UploadWaitingCoversAsync();
    }

    /// <summary>
    /// Tries everything that is left to do at once when the connection returns, and stops the repetitions while there is none
    /// </summary>
    private void OnConnectivityChanged()
    {
        if (_connectivity.IsOnline == false)
        {
            _sendRetry.Stop();
            _uploadRetry.Stop();

            return;
        }

        _sendRetry.Reset();
        _uploadRetry.Reset();

        if (_isPullDue || _store.GetSendable().Count > 0)
        {
            _ = SendAsync(null);
        }

        _ = UploadWaitingCoversAsync();
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _connectivity.Changed -= OnConnectivityChanged;

        _sendRetry.Dispose();
        _uploadRetry.Dispose();
    }

    #endregion // IDisposable
}