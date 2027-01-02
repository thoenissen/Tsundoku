using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Records scans of unknown ISBNs and keeps what the collection does not show about them: running assignments and the reasons of rejected
/// scans, dismissals, resolutions and assignments
/// </summary>
/// <remarks>
/// A scan that is not sent yet is part of the collection and is kept by the outbox, so nothing is lost when the app is closed. The state here
/// is kept until the application is reloaded or closed. Use <see cref="UnresolvedScanOverview"/> to read it together with the scans of the
/// collection.
/// </remarks>
public sealed class UnresolvedScanTracker
{
    #region Fields

    /// <summary>
    /// Collection containing the scans
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Changes the collection
    /// </summary>
    private readonly CommandDispatcher _dispatcher;

    /// <summary>
    /// Provides the point in time of a scan
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Entries by their ISBN
    /// </summary>
    private readonly Dictionary<string, UnresolvedScanTrackerEntry> _entries = new(StringComparer.Ordinal);

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UnresolvedScanTracker"/> class
    /// </summary>
    /// <param name="store">Collection containing the scans</param>
    /// <param name="dispatcher">Changes the collection</param>
    /// <param name="timeProvider">Provides the point in time of a scan</param>
    public UnresolvedScanTracker(CollectionStore store, CommandDispatcher dispatcher, TimeProvider timeProvider)
    {
        _store = store;
        _dispatcher = dispatcher;
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Events

    /// <summary>
    /// Raised after an entry has changed
    /// </summary>
    public event Action? Changed;

    #endregion // Events

    #region Properties

    /// <summary>
    /// Entries in no particular order
    /// </summary>
    public IReadOnlyCollection<UnresolvedScanTrackerEntry> Entries => _entries.Values;

    /// <summary>
    /// Number of changes of the entries, which tells whether the controls of a page may have moved
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>
    /// Whether the scan page is open, which shows a rejected receipt in every mode
    /// </summary>
    public bool IsPageOpen { get; private set; }

    /// <summary>
    /// Whether the scan page is open and shows the unresolved scans with their problems
    /// </summary>
    public bool AreScansShown { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Takes over what the scan page shows, which decides whether a rejection still has to be reported elsewhere
    /// </summary>
    /// <param name="mode">Mode of the open page, or <see langword="null"/> if the page is closed</param>
    public void SetPage(ScanMode? mode)
    {
        IsPageOpen = mode != null;
        AreScansShown = mode == ScanMode.Receive;
    }

    /// <summary>
    /// Finds the entry of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The entry, or <see langword="null"/> if there is nothing the collection does not show</returns>
    public UnresolvedScanTrackerEntry? Find(string isbn)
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
        return Find(isbn) is { RejectedCommand: not null } or { Assignment: not null }
               || GetOpenScans(isbn).Count > 0;
    }

    /// <summary>
    /// Checks whether an ISBN is being assigned
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns><see langword="true"/> if the assignment is not answered yet</returns>
    public bool IsAssigning(string isbn)
    {
        return Find(isbn)?.Assignment != null;
    }

    /// <summary>
    /// Records the scan of an unknown ISBN without waiting for the server, unless the ISBN already has an open scan
    /// </summary>
    /// <param name="isbn">ISBN</param>
    public void Record(string isbn)
    {
        if (IsOpen(isbn) == false)
        {
            _ = SendScanAsync(isbn, _timeProvider.GetUtcNow());
        }
    }

    /// <summary>
    /// Sends a rejected scan again with a new command, because the server would reject the same one again
    /// </summary>
    /// <param name="isbn">ISBN</param>
    public void Retry(string isbn)
    {
        if (Find(isbn) is { RejectedCommand: { } command, Assignment: null } entry)
        {
            entry.RejectedCommand = null;

            _ = SendScanAsync(isbn, command.ScannedAt);
        }
    }

    /// <summary>
    /// Dismisses all open scans of an ISBN, unless it is being assigned. A rejected scan is only forgotten.
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Every attempt creates new commands, because dismissing a scan twice is harmless.
    /// </remarks>
    public async Task DismissAsync(string isbn)
    {
        if (IsAssigning(isbn))
        {
            return;
        }

        _entries.Remove(isbn);

        NotifyChanged();

        var commands = GetOpenScans(isbn).Select(scan => new DismissUnresolvedScanCommand
                                                         {
                                                             EntityId = scan.Id,
                                                             BaseVersion = scan.Version
                                                         })
                                         .ToList();

        await SendAsync(isbn, commands, UnresolvedScanProblem.DismissFailed);
    }

    /// <summary>
    /// Resolves all open scans of an ISBN with the volume that has it, unless the ISBN is being assigned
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

        // The ISBN has a volume now, so neither an earlier problem nor a rejected scan matters anymore.
        if (_entries.Remove(isbn))
        {
            NotifyChanged();
        }

        var commands = GetOpenScans(isbn).Select(scan => new ResolveUnresolvedScanCommand
                                                         {
                                                             EntityId = scan.Id,
                                                             BaseVersion = scan.Version,
                                                             VolumeId = volumeId
                                                         })
                                         .ToList();

        await SendAsync(isbn, commands, UnresolvedScanProblem.ResolveFailed);
    }

    /// <summary>
    /// Registers a new assignment, which the user has just confirmed
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="volumeId">Identifier of the changed or created volume</param>
    /// <param name="isCoverExpected">Whether the volume should get the cover found by the lookup</param>
    /// <returns>The assignment, or <see langword="null"/> if another one is not answered yet</returns>
    public UnresolvedScanAssignment? BeginAssignment(string isbn, Guid volumeId, bool isCoverExpected)
    {
        var now = _timeProvider.GetUtcNow();
        var scannedAt = UnresolvedScanOverview.Find(_store, this, isbn)?.ScannedAt ?? now;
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
                               ScannedAt = scannedAt,
                               ConfirmedAt = now
                           };

        NotifyChanged();

        return entry.Assignment;
    }

    /// <summary>
    /// Takes over that an assignment could not be sent yet. The outbox sends it again, and it stays registered until it is answered.
    /// </summary>
    /// <param name="assignment">Assignment</param>
    public void MarkAssignmentWaiting(UnresolvedScanAssignment assignment)
    {
        assignment.IsWaiting = true;

        NotifyChanged();
    }

    /// <summary>
    /// Takes over the answer to an assignment, of which only the reason of a rejection is kept
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="result">Result of the command that gives the ISBN to the volume</param>
    public void EndAssignment(string isbn, SyncCommandResult result)
    {
        if (Find(isbn) is not { Assignment: not null } entry)
        {
            return;
        }

        entry.Assignment = null;

        if (result.Status == SyncCommandStatus.Rejected)
        {
            entry.Problem = result.Error == SyncCommandError.DuplicateIsbn
                                ? UnresolvedScanProblem.DuplicateIsbn
                                : UnresolvedScanProblem.AssignmentRejected;
        }

        NotifyChanged();
    }

    /// <summary>
    /// Gets the open scans of an ISBN as the collection shows them, including one that is not sent yet
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The scans</returns>
    private List<UnresolvedScanDto> GetOpenScans(string isbn)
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
    private UnresolvedScanTrackerEntry GetOrAdd(string isbn)
    {
        if (_entries.TryGetValue(isbn, out var entry) == false)
        {
            entry = new UnresolvedScanTrackerEntry
                    {
                        Isbn = isbn
                    };

            _entries.Add(isbn, entry);
        }

        return entry;
    }

    /// <summary>
    /// Sends the command that stores a scan and keeps it if the server rejects it
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="scannedAt">Point in time of the scan</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendScanAsync(string isbn, DateTimeOffset scannedAt)
    {
        var command = new CreateUnresolvedScanCommand
                      {
                          EntityId = Guid.CreateVersion7(),
                          BaseVersion = 0,
                          Isbn = isbn,
                          ScannedAt = scannedAt
                      };
        var sending = DispatchAsync([command]);

        NotifyChanged();

        if ((await sending)[0].Status == SyncCommandStatus.Rejected)
        {
            GetOrAdd(isbn).RejectedCommand = command;

            NotifyChanged();
        }
    }

    /// <summary>
    /// Sends the commands that end scans and keeps the problem if the server rejects one of them and a scan is still open
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="commands">Commands</param>
    /// <param name="problem">Problem to keep</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendAsync(string isbn, IReadOnlyList<SyncCommand> commands, UnresolvedScanProblem problem)
    {
        if (commands.Count == 0)
        {
            return;
        }

        var results = await DispatchAsync(commands);

        if (results.Any(result => result.Status == SyncCommandStatus.Rejected) && IsOpen(isbn))
        {
            GetOrAdd(isbn).Problem = problem;
        }

        NotifyChanged();
    }

    /// <summary>
    /// Dispatches commands and waits for the answer, however long it takes
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>Results in the order of the commands</returns>
    private async Task<IReadOnlyList<SyncCommandResult>> DispatchAsync(IReadOnlyList<SyncCommand> commands)
    {
        var submission = await _dispatcher.DispatchAsync(commands, null, _ => AreScansShown);

        return submission.Results ?? await submission.Completion;
    }

    /// <summary>
    /// Removes the entries without content and notifies the pages
    /// </summary>
    private void NotifyChanged()
    {
        var empty = _entries.Values
                            .Where(entry => entry is { RejectedCommand: null, Assignment: null, Problem: UnresolvedScanProblem.None })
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