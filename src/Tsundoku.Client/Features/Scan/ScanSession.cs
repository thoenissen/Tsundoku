using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Scans of the user with their mode, results and the list of the receipts, which are kept until the application is reloaded or closed
/// </summary>
/// <remarks>
/// A request outlives the page, and several volumes can be received while earlier requests are unanswered. An unanswered change is kept by the
/// outbox: it is sent again automatically, also after a restart, and the session takes over the answer however late it comes.
/// </remarks>
public sealed class ScanSession
{
    #region Fields

    /// <summary>
    /// Collection containing the volumes
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Changes the collection
    /// </summary>
    private readonly CommandDispatcher _dispatcher;

    /// <summary>
    /// Records the scans of unknown ISBNs
    /// </summary>
    private readonly UnresolvedScanTracker _tracker;

    /// <summary>
    /// Receipts, starting with the newest, with at most one per volume
    /// </summary>
    private readonly List<ScanReceipt> _receipts = [];

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanSession"/> class
    /// </summary>
    /// <param name="store">Collection containing the volumes</param>
    /// <param name="dispatcher">Changes the collection</param>
    /// <param name="tracker">Records the scans of unknown ISBNs</param>
    public ScanSession(CollectionStore store, CommandDispatcher dispatcher, UnresolvedScanTracker tracker)
    {
        _store = store;
        _dispatcher = dispatcher;
        _tracker = tracker;

        _store.Changed += UpdateReceivedAt;
    }

    #endregion // Constructor

    #region Events

    /// <summary>
    /// Raised after the session has changed
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when the server has rejected a receipt after the scan. Not raised after an undo, because the user is then looking at the entry,
    /// and not for a receipt that is only waiting to be sent.
    /// </summary>
    public event Action? ReceiptFailed;

    #endregion // Events

    #region Properties

    /// <summary>
    /// What a scan does
    /// </summary>
    public ScanMode Mode { get; private set; }

    /// <summary>
    /// Result of the last scan or assignment in the mode <see cref="ScanMode.Receive"/>, or <see langword="null"/> if there is none
    /// </summary>
    /// <remarks>
    /// Without a volume, the ISBN is the one the page offers to assign.
    /// </remarks>
    public ReceiveResult? LastResult { get; private set; }

    /// <summary>
    /// ISBN scanned last in the mode <see cref="ScanMode.Check"/>, or <see langword="null"/> if there is none
    /// </summary>
    public string? CheckedIsbn { get; private set; }

    /// <summary>
    /// Receipts that have not been undone, starting with the newest
    /// </summary>
    public IReadOnlyList<ScanReceipt> Receipts => _receipts;

    /// <summary>
    /// Number of changes of the session, which tells whether the controls of the page may have moved
    /// </summary>
    public int Revision { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Switches the mode and removes the last result, which belongs to the other mode
    /// </summary>
    /// <param name="mode">New mode</param>
    /// <returns><see langword="true"/> if a result was removed</returns>
    public bool SwitchMode(ScanMode mode)
    {
        if (Mode == mode)
        {
            return false;
        }

        var hasResult = LastResult != null || CheckedIsbn != null;

        Mode = mode;
        LastResult = null;
        CheckedIsbn = null;

        NotifyChanged();

        return hasResult;
    }

    /// <summary>
    /// Keeps an ISBN, whose volume the page shows
    /// </summary>
    /// <param name="isbn">ISBN</param>
    public void Check(string isbn)
    {
        CheckedIsbn = isbn;

        NotifyChanged();
    }

    /// <summary>
    /// Marks the volume with an ISBN as received, or records the scan if no volume has the ISBN, without waiting for the server
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The outcome</returns>
    /// <remarks>
    /// Receiving a volume also resolves the open scans of its ISBN. Their commands are sent in a request of their own, because the ones of
    /// the receipt prove that it is the scan's own.
    /// </remarks>
    public ReceiveOutcome Receive(string isbn)
    {
        // While the ISBN is being assigned, the store already shows the volume with it, but the server can still reject the assignment.
        var volume = _tracker.IsAssigning(isbn)
                         ? null
                         : _store.FindVolumeByIsbn(isbn);

        if (volume == null)
        {
            LastResult = CreateUnknownResult(isbn);

            _tracker.Record(isbn);

            NotifyChanged();

            return ReceiveOutcome.UnknownIsbn;
        }

        var result = CreateResult(isbn, volume, null, false);

        LastResult = result;

        SendReceipt(result);
        ResolveScans(isbn, volume);

        return result.Outcome;
    }

    /// <summary>
    /// Marks a volume as received after an ISBN was assigned to it, unless it was already received
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="confirmedAt">Point in time at which the user confirmed the assignment, which becomes the one of the receipt</param>
    /// <param name="isCoverMissing">Whether the volume was created or has got its ISBN without the cover of the lookup it should get</param>
    /// <remarks>
    /// The result is only shown if the user has not scanned another book or switched the mode in the meantime. The scans are resolved after
    /// the receipt, so that at any time either the receipt is stored or the scans are still open.
    /// </remarks>
    public void ReceiveAssigned(string isbn, DateTimeOffset confirmedAt, bool isCoverMissing)
    {
        if (_store.FindVolumeByIsbn(isbn) is not { } volume)
        {
            return;
        }

        var result = CreateResult(isbn, volume, confirmedAt, isCoverMissing);

        if (Mode == ScanMode.Receive
            && (LastResult == null || LastResult.Isbn == isbn))
        {
            LastResult = result;
        }

        SendReceipt(result);
        ResolveScans(isbn, volume);
    }

    /// <summary>
    /// Shows an unresolved scan again, so that its ISBN can be assigned
    /// </summary>
    /// <param name="isbn">ISBN</param>
    public void Open(string isbn)
    {
        Mode = ScanMode.Receive;
        CheckedIsbn = null;
        LastResult = CreateUnknownResult(isbn);

        NotifyChanged();
    }

    /// <summary>
    /// Removes the result if it is the one of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    public void Close(string isbn)
    {
        if (LastResult?.Isbn == isbn)
        {
            LastResult = null;

            NotifyChanged();
        }
    }

    /// <summary>
    /// Checks whether a receipt can be undone, which is only possible if it is certainly the scan's own and still the current one
    /// </summary>
    /// <param name="receipt">Receipt</param>
    /// <returns><see langword="true"/> if the receipt can be undone</returns>
    public bool CanUndo(ScanReceipt receipt)
    {
        return receipt.IsRunning == false
               && receipt is { Problem: ScanReceiptProblem.None, IsOwn: true }
               && IsCurrent(receipt, _store.FindVolume(receipt.Volume.Id));
    }

    /// <summary>
    /// Restores the status before a receipt and reopens the order item the receipt has delivered
    /// </summary>
    /// <param name="receipt">Receipt</param>
    public void Undo(ScanReceipt receipt)
    {
        if (CanUndo(receipt) == false
            || _store.FindVolume(receipt.Volume.Id) is not { } volume)
        {
            return;
        }

        var hasDeliveredItem = volume.ReceivedAt != null
                               && _store.GetOrderItemsOfVolume(volume.Id).Any(item => item.DeliveredAt == volume.ReceivedAt);

        receipt.Commands = VolumeCommands.UndoReceipt(volume, receipt.PreviousStatus, hasDeliveredItem);
        receipt.IsUndo = true;

        if (LastResult?.Volume?.Id == volume.Id)
        {
            LastResult = null;
        }

        _ = SendAsync(receipt, false);
    }

    /// <summary>
    /// Creates the result of an ISBN no volume has
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The result</returns>
    private static ReceiveResult CreateUnknownResult(string isbn)
    {
        return new ReceiveResult
               {
                   Isbn = isbn,
                   Outcome = ReceiveOutcome.UnknownIsbn
               };
    }

    /// <summary>
    /// Gets the problem of a change from the answer of the server
    /// </summary>
    /// <param name="results">Results of the commands</param>
    /// <returns>The problem</returns>
    private static ScanReceiptProblem GetProblem(IReadOnlyList<SyncCommandResult> results)
    {
        return results.Any(result => result.Status == SyncCommandStatus.Rejected)
                   ? ScanReceiptProblem.NotSaved
                   : ScanReceiptProblem.None;
    }

    /// <summary>
    /// Creates the receipt of a volume that is not received yet
    /// </summary>
    /// <param name="volume">Volume as the store shows it</param>
    /// <param name="confirmedAt">Point in time of the receipt, or <see langword="null"/> if it is the current one</param>
    /// <returns>The receipt</returns>
    private static ScanReceipt CreateReceipt(VolumeDto volume, DateTimeOffset? confirmedAt)
    {
        return new ScanReceipt
               {
                   Volume = volume,
                   PreviousStatus = volume.Status,
                   ReceivedVersion = volume.Version + 1,
                   Commands = [
                                  VolumeCommands.MarkReceived(volume) with
                                                                      {
                                                                          ReceivedAt = confirmedAt
                                                                      }
                              ]
               };
    }

    /// <summary>
    /// Checks whether the volume still has the receipt made by scanning and not a later one
    /// </summary>
    /// <param name="receipt">Receipt</param>
    /// <param name="volume">Volume as the store shows it, or <see langword="null"/> if it is deleted</param>
    /// <returns><see langword="true"/> if the receipt is the current one</returns>
    /// <remarks>
    /// The version changes with every value of the volume, the point in time only with another receipt. It is not known before the store has
    /// shown the version of the receipt.
    /// </remarks>
    private static bool IsCurrent(ScanReceipt receipt, VolumeDto? volume)
    {
        return volume?.Status == VolumeStatus.Received
               && (volume.Version == receipt.ReceivedVersion
                   || (receipt.ReceivedAt != null && volume.ReceivedAt == receipt.ReceivedAt));
    }

    /// <summary>
    /// Decides whether a volume has to be received and adds its receipt to the list
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="volume">Volume with the ISBN as the store shows it</param>
    /// <param name="confirmedAt">Point in time at which the user confirmed that the volume gets the ISBN, or <see langword="null"/> if it already had it</param>
    /// <param name="isCoverMissing">Whether the volume was created or has got its ISBN without the cover of the lookup it should get</param>
    /// <returns>The result; the receipt is not sent yet</returns>
    private ReceiveResult CreateResult(string isbn, VolumeDto volume, DateTimeOffset? confirmedAt, bool isCoverMissing)
    {
        var earlierReceipt = _receipts.Find(receipt => receipt.Volume.Id == volume.Id);

        // The store shows waiting changes in their order, so its status is the one the next command meets.
        var isReceived = volume.Status == VolumeStatus.Received;
        var receipt = isReceived
                          ? earlierReceipt
                          : CreateReceipt(volume, confirmedAt);

        if (isReceived == false && receipt != null)
        {
            if (earlierReceipt != null)
            {
                _receipts.Remove(earlierReceipt);
            }

            _receipts.Insert(0, receipt);
        }

        return new ReceiveResult
               {
                   Isbn = isbn,
                   Outcome = isReceived
                                 ? ReceiveOutcome.AlreadyReceived
                                 : ReceiveOutcome.Received,
                   Volume = volume,
                   Receipt = receipt,
                   IsAssigned = confirmedAt != null,
                   IsCoverMissing = isCoverMissing
               };
    }

    /// <summary>
    /// Sends the receipt of a result if the volume was not received before
    /// </summary>
    /// <param name="result">Result</param>
    private void SendReceipt(ReceiveResult result)
    {
        if (result is { Outcome: ReceiveOutcome.Received, Receipt: { } receipt })
        {
            _ = SendAsync(receipt, true);
        }
        else
        {
            NotifyChanged();
        }
    }

    /// <summary>
    /// Resolves the open scans of an ISBN without waiting for the server
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="volume">Volume with the ISBN</param>
    private void ResolveScans(string isbn, VolumeDto volume)
    {
        if (_tracker.IsOpen(isbn))
        {
            _ = _tracker.ResolveAsync(isbn, volume.Id);
        }
    }

    /// <summary>
    /// Checks whether the answer of the server proves that the current receipt of the volume was made by scanning
    /// </summary>
    /// <param name="receipt">Receipt whose scan was answered</param>
    /// <param name="results">Results of its commands</param>
    /// <returns><see langword="true"/> if it is proven</returns>
    /// <remarks>
    /// <see cref="SyncCommandStatus.Conflict"/> means that the volume had been changed elsewhere, perhaps to received.
    /// <see cref="SyncCommandStatus.Duplicate"/> hides whether the lost first answer was a conflict.
    /// <see cref="SyncCommandStatus.Applied"/> alone is not enough: somebody else can have changed the volume again before the pull, so the
    /// store also has to show the version that results from the receipt.
    /// </remarks>
    private bool IsProvenOwn(ScanReceipt receipt, IReadOnlyList<SyncCommandResult> results)
    {
        return results.All(result => result.Status == SyncCommandStatus.Applied)
               && IsCurrent(receipt, _store.FindVolume(receipt.Volume.Id));
    }

    /// <summary>
    /// Takes over the points in time of the own receipts while the store shows the version that results from them
    /// </summary>
    private void UpdateReceivedAt()
    {
        foreach (var receipt in _receipts.Where(receipt => receipt.IsOwn))
        {
            if (_store.FindVolume(receipt.Volume.Id) is { Status: VolumeStatus.Received } volume
                && volume.Version == receipt.ReceivedVersion)
            {
                receipt.ReceivedAt = volume.ReceivedAt;
            }
        }
    }

    /// <summary>
    /// Sends the commands of a receipt, waits for the answer and takes it over, unless a newer scan has replaced the receipt in the meantime
    /// </summary>
    /// <param name="receipt">Receipt</param>
    /// <param name="isScan">Whether a scan has started the change</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendAsync(ScanReceipt receipt, bool isScan)
    {
        receipt.IsRunning = true;

        NotifyChanged();

        // The open page shows a rejected receipt of the list in every mode.
        var submission = await _dispatcher.DispatchAsync(receipt.Commands, null, _ => _tracker.IsPageOpen && _receipts.Contains(receipt));

        if (submission.Results == null)
        {
            receipt.IsWaiting = true;

            NotifyChanged();
        }

        var results = submission.Results ?? await submission.Completion;

        receipt.IsRunning = false;
        receipt.IsWaiting = false;
        receipt.Problem = GetProblem(results);

        // An undo is only sent for an own receipt, which stays one whatever the answer to the undo is.
        if (receipt.IsUndo == false)
        {
            receipt.IsOwn = IsProvenOwn(receipt, results);

            UpdateReceivedAt();
        }

        if (_receipts.Contains(receipt) == false)
        {
            return;
        }

        var hasFailed = receipt.Problem != ScanReceiptProblem.None;

        if (receipt.IsUndo && hasFailed == false)
        {
            _receipts.Remove(receipt);
        }

        NotifyChanged();

        if (isScan && hasFailed)
        {
            ReceiptFailed?.Invoke();
        }
    }

    /// <summary>
    /// Notifies the page of a change
    /// </summary>
    private void NotifyChanged()
    {
        Revision++;

        Changed?.Invoke();
    }

    #endregion // Methods
}