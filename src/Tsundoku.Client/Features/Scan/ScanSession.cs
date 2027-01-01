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
    public ScanSession(CollectionStore store, CommandDispatcher dispatcher)
    {
        _store = store;
        _dispatcher = dispatcher;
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
    /// Result of the last scan in the mode <see cref="ScanMode.Receive"/>, or <see langword="null"/> if there is none
    /// </summary>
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
    /// Marks the volume with an ISBN as received, without waiting for the server
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The outcome</returns>
    public ReceiveOutcome Receive(string isbn)
    {
        var volume = _store.FindVolumeByIsbn(isbn);
        var earlierReceipt = _receipts.Find(receipt => receipt.Volume.Id == volume?.Id);

        // The shown status is not reliable as long as a change is unconfirmed: the server may have stored an undo whose answer was lost.
        var isUnconfirmed = earlierReceipt?.Problem == ScanReceiptProblem.Unconfirmed;

        if (volume == null
            || (volume.Status == VolumeStatus.Received && isUnconfirmed == false))
        {
            LastResult = new ReceiveResult
                         {
                             Isbn = isbn,
                             Outcome = volume == null
                                           ? ReceiveOutcome.UnknownIsbn
                                           : ReceiveOutcome.AlreadyReceived,
                             Volume = volume,
                             Receipt = earlierReceipt
                         };

            NotifyChanged();

            return LastResult.Outcome;
        }

        // If the undo of an own receipt is unconfirmed, the new receipt continues the earlier one, whatever the server has stored of the undo.
        var isContinued = isUnconfirmed && earlierReceipt?.IsOwn == true;

        // Always a new command: the server would answer a repeated one as a duplicate, even if the volume was changed again after it.
        var receipt = new ScanReceipt
                      {
                          Volume = volume,
                          PreviousStatus = earlierReceipt != null && isContinued
                                               ? earlierReceipt.PreviousStatus
                                               : volume.Status,
                          IsOwn = isContinued,
                          Commands = [VolumeCommands.MarkReceived(volume)]
                      };

        if (earlierReceipt != null)
        {
            _receipts.Remove(earlierReceipt);
        }

        _receipts.Insert(0, receipt);

        LastResult = new ReceiveResult
                     {
                         Isbn = isbn,
                         Outcome = ReceiveOutcome.Received,
                         Volume = volume,
                         Receipt = receipt
                     };

        _ = SendAsync(receipt, true);

        return ReceiveOutcome.Received;
    }

    /// <summary>
    /// Checks whether a receipt can be undone, which is only possible if it is certainly the scan's own and the volume is still received
    /// </summary>
    /// <param name="receipt">Receipt</param>
    /// <returns><see langword="true"/> if the receipt can be undone</returns>
    public bool CanUndo(ScanReceipt receipt)
    {
        return receipt.IsRunning == false
               && receipt.Problem == ScanReceiptProblem.None
               && receipt.IsOwn
               && _store.FindVolume(receipt.Volume.Id)?.Status == VolumeStatus.Received;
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
    /// Sends the last change of a receipt again if the server did not answer it
    /// </summary>
    /// <param name="receipt">Receipt</param>
    public void Retry(ScanReceipt receipt)
    {
        if (receipt.IsRunning == false && receipt.Problem == ScanReceiptProblem.Unconfirmed)
        {
            _ = SendAsync(receipt, false);
        }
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
    /// Checks whether the answer of the server proves that a receipt has changed the volume from the status the store showed at the scan
    /// </summary>
    /// <param name="receipt">Receipt</param>
    /// <param name="results">Results of its commands, or <see langword="null"/> if the server did not answer</param>
    /// <returns><see langword="true"/> if it is proven</returns>
    /// <remarks>
    /// <see cref="SyncCommandStatus.Conflict"/> means that the volume had been changed elsewhere, perhaps to received.
    /// <see cref="SyncCommandStatus.Duplicate"/> hides whether the lost first answer was a conflict.
    /// </remarks>
    private static bool IsProvenOwn(ScanReceipt receipt, IReadOnlyList<SyncCommandResult>? results)
    {
        return receipt.Volume.Status != VolumeStatus.Received
               && results?.All(result => result.Status == SyncCommandStatus.Applied) == true;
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
        receipt.IsOwn = receipt.IsOwn || IsProvenOwn(receipt, results);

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