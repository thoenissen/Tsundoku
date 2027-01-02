using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Scans of the user with their mode, results and receipts, which are kept until the application is reloaded or closed
/// </summary>
/// <remarks>
/// A request outlives the page, and several volumes can be received while earlier requests are unanswered.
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
    private readonly UnresolvedScanQueue _queue;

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
    /// <param name="queue">Records the scans of unknown ISBNs</param>
    public ScanSession(CollectionStore store, CommandDispatcher dispatcher, UnresolvedScanQueue queue)
    {
        _store = store;
        _dispatcher = dispatcher;
        _queue = queue;

        _store.Changed += UpdateReceivedAt;
    }

    #endregion // Constructor

    #region Events

    /// <summary>
    /// Raised after the session has changed
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when a receipt turns out as not saved or not confirmed after the scan. Not raised after an undo or a repetition, because
    /// the user is then looking at the entry.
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
        var volume = _queue.IsAssigning(isbn)
                         ? null
                         : _store.FindVolumeByIsbn(isbn);

        if (volume == null)
        {
            LastResult = CreateUnknownResult(isbn);

            _queue.Record(isbn);

            NotifyChanged();

            return ReceiveOutcome.UnknownIsbn;
        }

        var result = CreateResult(isbn, volume, false, false);

        LastResult = result;

        SendReceipt(result);
        ResolveScans(isbn, volume);

        return result.Outcome;
    }

    /// <summary>
    /// Marks a volume as received after an ISBN was assigned to it, unless it was already received
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="isCoverMissing">Whether the volume was created or has got its ISBN without the cover of the lookup it should get</param>
    /// <remarks>
    /// The result is only shown if the user has not scanned another book or switched the mode in the meantime.
    /// </remarks>
    public void ReceiveAssigned(string isbn, bool isCoverMissing)
    {
        if (_store.FindVolumeByIsbn(isbn) is not { } volume)
        {
            return;
        }

        var result = CreateResult(isbn, volume, true, isCoverMissing);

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
               && receipt.Problem == ScanReceiptProblem.None
               && receipt.IsOwn
               && IsCurrent(receipt, _store.FindVolume(receipt.Volume.Id));
    }

    /// <summary>
    /// Checks whether the last change of a receipt is unanswered and can be sent again, also while this is being done
    /// </summary>
    /// <param name="receipt">Receipt</param>
    /// <returns><see langword="true"/> if the change can be repeated</returns>
    /// <remarks>
    /// An undo is not repeated if the store shows another receipt: if the server has not stored the undo, it would revert this one.
    /// </remarks>
    public bool CanRetry(ScanReceipt receipt)
    {
        if (receipt.Problem != ScanReceiptProblem.Unconfirmed)
        {
            return false;
        }

        var volume = _store.FindVolume(receipt.Volume.Id);

        return receipt.IsUndo == false
               || volume?.Status != VolumeStatus.Received
               || IsCurrent(receipt, volume);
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
    /// Sends the last change of a receipt again if this is possible and not being done yet
    /// </summary>
    /// <param name="receipt">Receipt</param>
    public void Retry(ScanReceipt receipt)
    {
        if (receipt.IsRunning == false && CanRetry(receipt))
        {
            _ = SendAsync(receipt, false);
        }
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
    /// <param name="results">Results of the commands, or <see langword="null"/> if the server did not answer</param>
    /// <returns>The problem</returns>
    /// <remarks>
    /// Without an answer, the store is no evidence that the change was saved: if the pull failed as well, it can show an old status.
    /// </remarks>
    private static ScanReceiptProblem GetProblem(IReadOnlyList<SyncCommandResult>? results)
    {
        if (results == null)
        {
            return ScanReceiptProblem.Unconfirmed;
        }

        return results.Any(result => result.Status == SyncCommandStatus.Rejected)
                   ? ScanReceiptProblem.NotSaved
                   : ScanReceiptProblem.None;
    }

    /// <summary>
    /// Creates the receipt of a scanned volume
    /// </summary>
    /// <param name="volume">Volume as the store shows it</param>
    /// <param name="unconfirmedReceipt">Earlier receipt of the volume if its last change is unconfirmed; otherwise <see langword="null"/></param>
    /// <returns>The receipt</returns>
    private static ScanReceipt CreateReceipt(VolumeDto volume, ScanReceipt? unconfirmedReceipt)
    {
        // Only an undo of an own receipt can be continued. If the receipt itself is unconfirmed, it may be the one of somebody else.
        var undoneReceipt = unconfirmedReceipt?.IsOwn == true
                                ? unconfirmedReceipt
                                : null;
        var isStillReceived = undoneReceipt != null && IsCurrent(undoneReceipt, volume);

        // The first of two commands has set the volume to ordered, and the second one is based on the resulting version.
        var isPartlyUndone = undoneReceipt is { Commands.Count: > 1 }
                             && volume.Status == VolumeStatus.Ordered
                             && volume.Version == undoneReceipt.Commands[1].BaseVersion;

        long? receivedVersion = volume.Status == VolumeStatus.Received
                                    ? null
                                    : volume.Version + 1;

        // Always a new command: the server would answer a repeated one as a duplicate, even if the volume was changed again after it.
        return new ScanReceipt
               {
                   Volume = volume,
                   PreviousStatus = undoneReceipt != null && (isStillReceived || isPartlyUndone)
                                        ? undoneReceipt.PreviousStatus
                                        : volume.Status,
                   ReceivedVersion = isStillReceived
                                         ? volume.Version
                                         : receivedVersion,
                   ReceivedAt = isStillReceived
                                    ? undoneReceipt?.ReceivedAt
                                    : null,
                   Commands = [VolumeCommands.MarkReceived(volume)]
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
    /// <param name="isAssigned">Whether the ISBN was assigned to the volume right before</param>
    /// <param name="isCoverMissing">Whether the volume was created or has got its ISBN without the cover of the lookup it should get</param>
    /// <returns>The result; the receipt is not sent yet</returns>
    private ReceiveResult CreateResult(string isbn, VolumeDto volume, bool isAssigned, bool isCoverMissing)
    {
        var earlierReceipt = _receipts.Find(receipt => receipt.Volume.Id == volume.Id);

        // The shown status is not reliable as long as a change is unconfirmed: the server may have stored an undo whose answer was lost.
        var isUnconfirmed = earlierReceipt?.Problem == ScanReceiptProblem.Unconfirmed;
        var isReceived = volume.Status == VolumeStatus.Received && isUnconfirmed == false;
        var receipt = isReceived
                          ? earlierReceipt
                          : CreateReceipt(volume, isUnconfirmed ? earlierReceipt : null);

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
                   IsAssigned = isAssigned,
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
        if (_queue.IsOpen(isbn))
        {
            _ = _queue.ResolveAsync(isbn, volume.Id);
        }
    }

    /// <summary>
    /// Checks whether the answer of the server proves that the current receipt of the volume was made by scanning
    /// </summary>
    /// <param name="receipt">Receipt whose scan was answered</param>
    /// <param name="results">Results of its commands, or <see langword="null"/> if the server did not answer</param>
    /// <returns><see langword="true"/> if it is proven</returns>
    /// <remarks>
    /// <see cref="SyncCommandStatus.Conflict"/> means that the volume had been changed elsewhere, perhaps to received.
    /// <see cref="SyncCommandStatus.Duplicate"/> hides whether the lost first answer was a conflict.
    /// <see cref="SyncCommandStatus.Applied"/> alone is not enough: the command was based on an earlier change that may have been lost, so the
    /// store also has to show the version that results from the receipt.
    /// </remarks>
    private bool IsProvenOwn(ScanReceipt receipt, IReadOnlyList<SyncCommandResult>? results)
    {
        return results?.All(result => result.Status == SyncCommandStatus.Applied) == true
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
    /// Sends the commands of a receipt and takes over the answer, unless a newer scan has replaced the receipt in the meantime
    /// </summary>
    /// <param name="receipt">Receipt</param>
    /// <param name="isScan">Whether a scan has started the change</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendAsync(ScanReceipt receipt, bool isScan)
    {
        receipt.IsRunning = true;

        NotifyChanged();

        var results = await _dispatcher.DispatchAsync(receipt.Commands);

        receipt.IsRunning = false;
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