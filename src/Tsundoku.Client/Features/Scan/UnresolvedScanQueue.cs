using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Records scans of unknown ISBNs and owns everything about them that is not part of the collection: scans that are not stored, failed
/// dismissals and resolutions, and assignments that are running, unanswered or rejected
/// </summary>
/// <remarks>
/// The state is kept until the application is reloaded or closed. Use <see cref="UnresolvedScanOverview"/> to read it together with the
/// scans of the collection.
/// </remarks>
public sealed class UnresolvedScanQueue
{
    #region Fields

    /// <summary>
    /// Collection containing the stored scans
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Changes the collection
    /// </summary>
    private readonly CommandDispatcher _dispatcher;

    /// <summary>
    /// Tells when the connection returns
    /// </summary>
    private readonly ConnectivityService _connectivity;

    /// <summary>
    /// Provides the point in time of a scan
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Entries by their ISBN
    /// </summary>
    private readonly Dictionary<string, UnresolvedScanQueueEntry> _entries = new(StringComparer.Ordinal);

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UnresolvedScanQueue"/> class
    /// </summary>
    /// <param name="store">Collection containing the stored scans</param>
    /// <param name="dispatcher">Changes the collection</param>
    /// <param name="connectivity">Tells when the connection returns</param>
    /// <param name="timeProvider">Provides the point in time of a scan</param>
    public UnresolvedScanQueue(CollectionStore store, CommandDispatcher dispatcher, ConnectivityService connectivity, TimeProvider timeProvider)
    {
        _store = store;
        _dispatcher = dispatcher;
        _connectivity = connectivity;
        _timeProvider = timeProvider;

        _store.Changed += DropStoredCommands;
        _connectivity.Changed += SendWaiting;
    }

    #endregion // Constructor

    #region Events

    /// <summary>
    /// Raised after the queue has changed
    /// </summary>
    public event Action? Changed;

    #endregion // Events

    #region Properties

    /// <summary>
    /// Entries in no particular order
    /// </summary>
    public IReadOnlyCollection<UnresolvedScanQueueEntry> Entries => _entries.Values;

    /// <summary>
    /// Number of changes of the queue, which tells whether the controls of a page may have moved
    /// </summary>
    public int Revision { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Finds the entry of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The entry, or <see langword="null"/> if the queue knows nothing about the ISBN</returns>
    public UnresolvedScanQueueEntry? Find(string isbn)
    {
        return _entries.GetValueOrDefault(isbn);
    }

    /// <summary>
    /// Checks whether an ISBN has an open scan, stored or not, or an unanswered assignment
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns><see langword="true"/> if there is something left to do for the ISBN</returns>
    public bool IsOpen(string isbn)
    {
        return Find(isbn) is { Command: not null } or { Assignment: not null }
               || GetStoredScans(isbn).Count > 0;
    }

    /// <summary>
    /// Checks whether an ISBN is being assigned
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns><see langword="true"/> if the assignment is not answered yet</returns>
    public bool IsAssigning(string isbn)
    {
        return Find(isbn)?.Assignment?.IsRunning == true;
    }

    /// <summary>
    /// Records the scan of an unknown ISBN without waiting for the server, unless the ISBN already has an open scan
    /// </summary>
    /// <param name="isbn">ISBN</param>
    public void Record(string isbn)
    {
        if (IsOpen(isbn))
        {
            return;
        }

        var entry = new UnresolvedScanQueueEntry
                    {
                        Isbn = isbn,
                        Command = CreateCommand(isbn, _timeProvider.GetUtcNow())
                    };

        _entries[isbn] = entry;

        Send([entry]);
    }

    /// <summary>
    /// Sends a scan again that is not stored
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <remarks>
    /// An unanswered command is repeated, so that the server recognizes it. Instead of a rejected one, a new command is sent, because the
    /// server would reject the same one again.
    /// </remarks>
    public void Retry(string isbn)
    {
        if (Find(isbn) is not { Command: { } command, IsSending: false, Assignment: null } entry)
        {
            return;
        }

        if (entry.IsRejected)
        {
            entry.Command = CreateCommand(isbn, command.ScannedAt);
            entry.IsRejected = false;
        }

        Send([entry]);
    }

    /// <summary>
    /// Dismisses all open scans of an ISBN. A scan that is not stored is only removed from the queue.
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Every attempt creates new commands, because dismissing a scan twice is harmless.
    /// </remarks>
    public async Task DismissAsync(string isbn)
    {
        if (Find(isbn) is { } entry)
        {
            if (entry.IsSending || entry.Assignment != null)
            {
                return;
            }

            _entries.Remove(isbn);
        }

        var commands = GetStoredScans(isbn).Select(scan => new DismissUnresolvedScanCommand
                                                           {
                                                               EntityId = scan.Id,
                                                               BaseVersion = scan.Version
                                                           })
                                           .ToList();

        NotifyChanged();

        if (commands.Count == 0)
        {
            return;
        }

        var results = await _dispatcher.DispatchAsync(commands);

        if ((results == null || results.Any(result => result.Status == SyncCommandStatus.Rejected))
            && GetStoredScans(isbn).Count > 0)
        {
            GetOrAdd(isbn).Problem = UnresolvedScanProblem.DismissFailed;
        }

        NotifyChanged();
    }

    /// <summary>
    /// Resolves all open scans of an ISBN with the volume that already has it, and gives up an unanswered assignment
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="volumeId">Identifier of the volume with the ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ResolveAsync(string isbn, Guid volumeId)
    {
        if (IsAssigning(isbn))
        {
            return;
        }

        if (Find(isbn) is { } entry)
        {
            entry.Assignment = null;
            entry.Problem = UnresolvedScanProblem.None;

            await entry.Sending;

            DropRejectedCommand(entry);
            NotifyChanged();
        }

        var commands = CreateResolveCommands(isbn, volumeId);

        if (commands.Count == 0)
        {
            return;
        }

        // The queue can have changed while the scan was being sent.
        var sentEntry = Find(isbn);

        if (sentEntry?.Command != null)
        {
            sentEntry.IsSending = true;
        }

        var results = await _dispatcher.DispatchAsync(commands);

        if (sentEntry != null)
        {
            sentEntry.IsSending = false;

            ApplyResult(sentEntry, commands, results);
        }

        if ((results == null || results.Any(result => result.Status == SyncCommandStatus.Rejected))
            && IsOpen(isbn))
        {
            GetOrAdd(isbn).Problem = UnresolvedScanProblem.ResolveFailed;
        }

        NotifyChanged();
    }

    /// <summary>
    /// Waits until a scan that is being sent is answered
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task WaitUntilSentAsync(string isbn)
    {
        return Find(isbn)?.Sending ?? Task.CompletedTask;
    }

    /// <summary>
    /// Creates the commands that resolve all open scans of an ISBN, including one that is not stored because the server did not answer
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="volumeId">Identifier of the volume that gets or has the ISBN</param>
    /// <returns>The commands in the order in which they are executed</returns>
    public IReadOnlyList<SyncCommand> CreateResolveCommands(string isbn, Guid volumeId)
    {
        var commands = new List<SyncCommand>();

        if (Find(isbn) is { Command: { } command, IsRejected: false })
        {
            commands.Add(command);
            commands.Add(CreateResolveCommand(command.EntityId, 1, volumeId));
        }

        commands.AddRange(GetStoredScans(isbn).Select(scan => CreateResolveCommand(scan.Id, scan.Version, volumeId)));

        return commands;
    }

    /// <summary>
    /// Registers a new assignment as running
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="volumeId">Identifier of the changed or created volume</param>
    /// <param name="isCoverExpected">Whether the volume should get the cover found by the lookup</param>
    /// <returns>The assignment, or <see langword="null"/> if another one is running or unanswered</returns>
    public UnresolvedScanAssignment? BeginAssignment(string isbn, Guid volumeId, bool isCoverExpected)
    {
        var entry = GetOrAdd(isbn);

        if (entry.Assignment != null)
        {
            return null;
        }

        entry.Problem = UnresolvedScanProblem.None;
        entry.Assignment = new UnresolvedScanAssignment
                           {
                               VolumeId = volumeId,
                               IsCoverExpected = isCoverExpected,
                               ScannedAt = UnresolvedScanOverview.Find(_store, this, isbn)?.ScannedAt ?? _timeProvider.GetUtcNow()
                           };

        NotifyChanged();

        return entry.Assignment;
    }

    /// <summary>
    /// Registers an unanswered assignment as running again
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The assignment, or <see langword="null"/> if none is unanswered</returns>
    public UnresolvedScanAssignment? RepeatAssignment(string isbn)
    {
        if (Find(isbn)?.Assignment is not { IsRunning: false } assignment)
        {
            return null;
        }

        assignment.IsRunning = true;

        NotifyChanged();

        return assignment;
    }

    /// <summary>
    /// Takes over the answer to an assignment
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="results">Results of its commands, or <see langword="null"/> if the server did not answer</param>
    /// <param name="isAssigned">Whether the volume has the ISBN</param>
    /// <remarks>
    /// An unanswered assignment is kept with its commands. Of a rejected one, only the reason is kept.
    /// </remarks>
    public void EndAssignment(string isbn, IReadOnlyList<SyncCommandResult>? results, bool isAssigned)
    {
        if (Find(isbn) is not { Assignment: { } assignment } entry)
        {
            return;
        }

        assignment.IsRunning = false;

        if (isAssigned || results != null)
        {
            entry.Assignment = null;
        }

        if (isAssigned == false && results != null)
        {
            entry.Problem = results[0].Error == SyncCommandError.DuplicateIsbn
                                ? UnresolvedScanProblem.DuplicateIsbn
                                : UnresolvedScanProblem.AssignmentRejected;
        }

        ApplyResult(entry, assignment.Commands, results);

        if (isAssigned)
        {
            DropRejectedCommand(entry);
        }

        NotifyChanged();
    }

    /// <summary>
    /// Creates the command that stores a scan
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="scannedAt">Point in time of the scan</param>
    /// <returns>The command</returns>
    private static CreateUnresolvedScanCommand CreateCommand(string isbn, DateTimeOffset scannedAt)
    {
        return new CreateUnresolvedScanCommand
               {
                   EntityId = Guid.CreateVersion7(),
                   BaseVersion = 0,
                   Isbn = isbn,
                   ScannedAt = scannedAt
               };
    }

    /// <summary>
    /// Creates the command that resolves a scan
    /// </summary>
    /// <param name="scanId">Identifier of the scan</param>
    /// <param name="version">Version of the scan</param>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <returns>The command</returns>
    private static ResolveUnresolvedScanCommand CreateResolveCommand(Guid scanId, long version, Guid volumeId)
    {
        return new ResolveUnresolvedScanCommand
               {
                   EntityId = scanId,
                   BaseVersion = version,
                   VolumeId = volumeId
               };
    }

    /// <summary>
    /// Gives up the command of a scan the server rejected, because the ISBN has a volume now
    /// </summary>
    /// <param name="entry">Entry</param>
    private static void DropRejectedCommand(UnresolvedScanQueueEntry entry)
    {
        if (entry.IsRejected)
        {
            entry.Command = null;
            entry.IsRejected = false;
        }
    }

    /// <summary>
    /// Gets the open scans of an ISBN as the collection shows them, including one that is being sent
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The scans</returns>
    private List<UnresolvedScanDto> GetStoredScans(string isbn)
    {
        return _store.GetUnresolvedScans()
                     .Where(scan => scan.Isbn == isbn)
                     .ToList();
    }

    /// <summary>
    /// Gets the entry of an ISBN or adds an empty one
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The entry</returns>
    private UnresolvedScanQueueEntry GetOrAdd(string isbn)
    {
        if (_entries.TryGetValue(isbn, out var entry) == false)
        {
            entry = new UnresolvedScanQueueEntry
                    {
                        Isbn = isbn
                    };

            _entries.Add(isbn, entry);
        }

        return entry;
    }

    /// <summary>
    /// Sends the commands of scans in one request
    /// </summary>
    /// <param name="entries">Entries with a command that is not being sent</param>
    private void Send(IReadOnlyList<UnresolvedScanQueueEntry> entries)
    {
        foreach (var entry in entries)
        {
            entry.IsSending = true;
        }

        var sending = SendAsync(entries);

        foreach (var entry in entries)
        {
            entry.Sending = sending;
        }
    }

    /// <summary>
    /// Sends the commands of scans in one request and takes over the answer
    /// </summary>
    /// <param name="entries">Entries with a command</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendAsync(IReadOnlyList<UnresolvedScanQueueEntry> entries)
    {
        NotifyChanged();

        var commands = entries.Select(entry => entry.Command)
                              .OfType<SyncCommand>()
                              .ToList();
        var results = await _dispatcher.DispatchAsync(commands);

        foreach (var entry in entries)
        {
            entry.IsSending = false;

            ApplyResult(entry, commands, results);
        }

        NotifyChanged();
    }

    /// <summary>
    /// Takes over the result of the command that stores a scan
    /// </summary>
    /// <param name="entry">Entry</param>
    /// <param name="commands">Commands of the request</param>
    /// <param name="results">Results in the order of the commands, or <see langword="null"/> if the server did not answer</param>
    private void ApplyResult(UnresolvedScanQueueEntry entry, IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult>? results)
    {
        if (entry.Command is not { } command)
        {
            return;
        }

        if (results == null)
        {
            // The answer can be lost although the command was stored, which the pull after it shows.
            if (IsStored(command))
            {
                entry.Command = null;
            }
        }
        else if (commands.Contains(command))
        {
            var result = results.First(result => result.CommandId == command.CommandId);

            if (result.Status == SyncCommandStatus.Rejected)
            {
                entry.IsRejected = true;
            }
            else
            {
                entry.Command = null;
            }
        }
    }

    /// <summary>
    /// Checks whether the collection shows the scan of a command
    /// </summary>
    /// <param name="command">Command that is not being sent</param>
    /// <returns><see langword="true"/> if the scan is stored</returns>
    private bool IsStored(CreateUnresolvedScanCommand command)
    {
        return _store.GetUnresolvedScans().Any(scan => scan.Id == command.EntityId);
    }

    /// <summary>
    /// Gives up the commands of unanswered scans a later pull shows as stored
    /// </summary>
    private void DropStoredCommands()
    {
        var stored = _entries.Values
                             .Where(entry => entry.IsWaiting && entry.Command is { } command && IsStored(command))
                             .ToList();

        if (stored.Count == 0)
        {
            return;
        }

        foreach (var entry in stored)
        {
            entry.Command = null;
        }

        NotifyChanged();
    }

    /// <summary>
    /// Sends all waiting scans when the connection has returned
    /// </summary>
    private void SendWaiting()
    {
        if (_connectivity.IsOnline == false)
        {
            return;
        }

        var waiting = _entries.Values
                              .Where(entry => entry.IsWaiting)
                              .ToList();

        if (waiting.Count > 0)
        {
            Send(waiting);
        }
    }

    /// <summary>
    /// Removes the entries without content and notifies the pages
    /// </summary>
    private void NotifyChanged()
    {
        var empty = _entries.Values
                            .Where(entry => entry.Command == null && entry.Assignment == null && entry.Problem == UnresolvedScanProblem.None)
                            .Select(entry => entry.Isbn)
                            .ToList();

        foreach (var isbn in empty)
        {
            _entries.Remove(isbn);
        }

        Revision++;

        Changed?.Invoke();
    }

    #endregion // Methods
}